using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Orders.Data;

public class ProjectionResultQuery(IOptions<OrdersDataOptions> ordersDataOptions) : IProjectionResultQuery
{
    public async Task<IEnumerable<ProjectionResult>> SearchAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var options = Guard.AgainstNull(ordersDataOptions).Value;
        var result = new List<ProjectionResult>();

        await using var connection = new SqlConnection(options.ConnectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();

        command.CommandText = $"SELECT OrderId, ProjectionName, CompletedAt, Detail FROM [{options.Schema}].[ProjectionResult] WHERE OrderId = @OrderId";
        command.Parameters.AddWithValue("@OrderId", orderId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(new()
            {
                OrderId = reader.GetGuid(0),
                ProjectionName = reader.GetString(1),
                CompletedAt = reader.GetDateTimeOffset(2),
                Detail = reader.GetString(3)
            });
        }

        return result;
    }
}
