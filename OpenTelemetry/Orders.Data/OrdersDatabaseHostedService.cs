using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Orders.Data;

/// <summary>
///     Creates the database named in the connection string if it does not exist, along with the `ProjectionResult` table.
///     Registered before Recall, so that the event store's tables (created by Recall's own hosted services) have a database
///     to go in.  Every process runs it, so whichever starts first creates the structures.  The processes are usually
///     started at the same time, so both steps are serialized with an application lock, and retried should Sql Server
///     still reject one of the concurrent attempts.
/// </summary>
public class OrdersDatabaseHostedService(IOptions<OrdersDataOptions> ordersDataOptions, ILogger<OrdersDatabaseHostedService> logger) : IHostedService
{
    private const int DatabaseAlreadyExists = 1801;
    private const int MaximumAttempts = 5;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var options = Guard.AgainstNull(ordersDataOptions).Value;

        Guard.AgainstEmpty(options.ConnectionString);

        for (var attempt = 1;; attempt++)
        {
            try
            {
                await CreateDatabaseAsync(options.ConnectionString, cancellationToken).ConfigureAwait(false);
                await CreateTablesAsync(options, cancellationToken).ConfigureAwait(false);

                return;
            }
            catch (SqlException ex) when (attempt < MaximumAttempts && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("[OrdersDatabaseHostedService] : attempt {Attempt} of {MaximumAttempts} to create the database structures failed; retrying: {Message}", attempt, MaximumAttempts, ex.Message);

                SqlConnection.ClearAllPools();

                await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static async Task CreateDatabaseAsync(string connectionString, CancellationToken cancellationToken)
    {
        var connectionStringBuilder = new SqlConnectionStringBuilder(connectionString);
        var database = Guard.AgainstEmpty(connectionStringBuilder.InitialCatalog);

        connectionStringBuilder.InitialCatalog = "master";

        await using var connection = new SqlConnection(connectionStringBuilder.ConnectionString);

        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();

        command.CommandText = $@"
DECLARE @lock_result INT;
EXEC @lock_result = sp_getapplock @Resource = @LockResource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 30000;

IF @lock_result < 0
    THROW 50000, 'Failed to acquire database creation lock', 1;

BEGIN TRY
    IF DB_ID(@Database) IS NULL
        CREATE DATABASE [{database.Replace("]", "]]")}];

    EXEC sp_releaseapplock @Resource = @LockResource, @LockOwner = 'Session';
END TRY
BEGIN CATCH
    EXEC sp_releaseapplock @Resource = @LockResource, @LockOwner = 'Session';
    THROW;
END CATCH";
        command.CommandTimeout = 60;
        command.Parameters.AddWithValue("@Database", database);
        command.Parameters.AddWithValue("@LockResource", $"{typeof(OrdersDatabaseHostedService).FullName}/{database}");

        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (SqlException ex) when (ex.Number == DatabaseAlreadyExists)
        {
            // Another process created the database in the meantime.
        }
    }

    private static async Task CreateTablesAsync(OrdersDataOptions options, CancellationToken cancellationToken)
    {
        await using (var connection = new SqlConnection(options.ConnectionString))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            await using var command = connection.CreateCommand();

            command.CommandText = $@"
DECLARE @lock_result INT;
EXEC @lock_result = sp_getapplock @Resource = '{typeof(OrdersDatabaseHostedService).FullName}', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 15000;

IF @lock_result < 0
    THROW 50000, 'Failed to acquire schema lock', 1;

BEGIN TRY
    IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = '{options.Schema}')
        EXEC('CREATE SCHEMA [{options.Schema}]');

    IF OBJECT_ID(N'[{options.Schema}].[ProjectionResult]', N'U') IS NULL
        CREATE TABLE [{options.Schema}].[ProjectionResult]
        (
            [OrderId] UNIQUEIDENTIFIER NOT NULL,
            [ProjectionName] NVARCHAR(130) NOT NULL,
            [CompletedAt] DATETIMEOFFSET NOT NULL,
            [Detail] NVARCHAR(400) NOT NULL,
            CONSTRAINT [PK_ProjectionResult] PRIMARY KEY CLUSTERED ([OrderId], [ProjectionName])
        );

    EXEC sp_releaseapplock @Resource = '{typeof(OrdersDatabaseHostedService).FullName}', @LockOwner = 'Session';
END TRY
BEGIN CATCH
    EXEC sp_releaseapplock @Resource = '{typeof(OrdersDatabaseHostedService).FullName}', @LockOwner = 'Session';
    THROW;
END CATCH";

            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
