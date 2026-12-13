namespace Orders.Data;

public interface IProjectionResultQuery
{
    Task<IEnumerable<ProjectionResult>> SearchAsync(Guid orderId, CancellationToken cancellationToken = default);
}
