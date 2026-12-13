namespace Orders.WebApi;

public interface IOrderCompletionRecorder
{
    /// <summary>
    ///     Records the `orders.completed` and `orders.processing.duration` metrics the first time that an order is found to
    ///     have been processed by every projection.
    /// </summary>
    void Completed(Guid orderId, double durationMilliseconds);
}
