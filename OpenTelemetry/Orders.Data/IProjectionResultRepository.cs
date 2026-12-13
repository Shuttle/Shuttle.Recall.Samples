namespace Orders.Data;

public interface IProjectionResultRepository
{
    /// <summary>
    ///     Saves the result of a projection for an order, replacing an existing result: a projection may process an event
    ///     more than once (at-least-once), so the write is idempotent.
    /// </summary>
    Task SaveAsync(ProjectionResult projectionResult, CancellationToken cancellationToken = default);
}
