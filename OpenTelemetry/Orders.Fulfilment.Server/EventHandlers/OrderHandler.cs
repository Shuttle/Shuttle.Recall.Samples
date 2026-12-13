using Microsoft.Extensions.Logging;
using Orders.Data;
using Orders.Events.v1;
using Orders.Hosting;
using Shuttle.Recall;
using Shuttle.Recall.OpenTelemetry;

namespace Orders.Fulfilment.Server.EventHandlers;

public class OrderHandler(IWorkSimulator workSimulator, IProjectionResultRepository projectionResultRepository, ILogger<OrderHandler> logger) : IEventHandler<OrderRegistered>
{
    public async Task HandleAsync(IEventHandlerContext<OrderRegistered> context, CancellationToken cancellationToken = default)
    {
        var orderId = context.PrimitiveEvent.Id;
        var orderRegistered = context.Event;

        logger.LogInformation("[Fulfilment/OrderRegistered] : order id = '{OrderId}' / customer name = '{CustomerName}' / amount = {Amount}", orderId, orderRegistered.CustomerName, orderRegistered.Amount);

        await workSimulator.SimulateAsync("schedule-fulfilment", cancellationToken);

        var detail = $"Warehouse W-{Random.Shared.Next(1, 5)}, dispatch by {orderRegistered.RegisteredAt.AddDays(Random.Shared.Next(1, 4)):yyyy-MM-dd}";

        await projectionResultRepository.SaveAsync(new()
        {
            OrderId = orderId,
            ProjectionName = OrderProjections.Fulfilment,
            CompletedAt = DateTimeOffset.UtcNow,
            Detail = detail
        }, cancellationToken);

        // The projection's span, started by `Shuttle.Recall.OpenTelemetry`, is available from the middleware context's features.
        context.MiddlewareContext.Features.Get<CompositeActivityFeature>()?.Activity.SetTag("orders.projection.detail", detail);

        OrdersTelemetry.ProjectionLag.Record((DateTimeOffset.UtcNow - context.EventEnvelope.RecordedAt).TotalMilliseconds, new KeyValuePair<string, object?>("orders.projection", OrderProjections.Fulfilment));

        logger.LogInformation("[Fulfilment/Completed] : order id = '{OrderId}' / detail = '{Detail}'", orderId, detail);
    }
}
