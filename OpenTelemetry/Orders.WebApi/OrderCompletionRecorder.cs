using System.Collections.Concurrent;
using Orders.Hosting;

namespace Orders.WebApi;

public class OrderCompletionRecorder : IOrderCompletionRecorder
{
    private readonly ConcurrentDictionary<Guid, bool> _completed = new();

    public void Completed(Guid orderId, double durationMilliseconds)
    {
        if (!_completed.TryAdd(orderId, true))
        {
            return;
        }

        OrdersTelemetry.OrdersCompleted.Add(1);
        OrdersTelemetry.OrderProcessingDuration.Record(durationMilliseconds);
    }
}
