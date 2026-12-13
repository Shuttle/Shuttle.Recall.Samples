using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Orders.Data;

public class ProjectionResultRepository(IOptions<OrdersDataOptions> ordersDataOptions) : IProjectionResultRepository
{
    public async Task SaveAsync(ProjectionResult projectionResult, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(projectionResult);

        var options = Guard.AgainstNull(ordersDataOptions).Value;

        await using var connection = new SqlConnection(options.ConnectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();

        command.CommandText = $@"
MERGE [{options.Schema}].[ProjectionResult] WITH (HOLDLOCK) AS target
USING (SELECT @OrderId AS OrderId, @ProjectionName AS ProjectionName) AS source
ON target.OrderId = source.OrderId AND target.ProjectionName = source.ProjectionName
WHEN MATCHED THEN
    UPDATE SET CompletedAt = @CompletedAt, Detail = @Detail
WHEN NOT MATCHED THEN
    INSERT (OrderId, ProjectionName, CompletedAt, Detail) VALUES (@OrderId, @ProjectionName, @CompletedAt, @Detail);";

        command.Parameters.AddWithValue("@OrderId", projectionResult.OrderId);
        command.Parameters.AddWithValue("@ProjectionName", projectionResult.ProjectionName);
        command.Parameters.AddWithValue("@CompletedAt", projectionResult.CompletedAt);
        command.Parameters.AddWithValue("@Detail", projectionResult.Detail);

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
