using Microsoft.Extensions.Logging;
using Orders.Data;
using Orders.Events.v1;
using Orders.Hosting;
using Shuttle.Recall;
using Shuttle.Recall.OpenTelemetry;

namespace Orders.Risk.Server.EventHandlers;

public class OrderHandler(IWorkSimulator workSimulator, IProjectionResultRepository projectionResultRepository, ILogger<OrderHandler> logger) : IEventHandler<OrderRegistered>
{
    public async Task HandleAsync(IEventHandlerContext<OrderRegistered> context, CancellationToken cancellationToken = default)
    {
        var orderId = context.PrimitiveEvent.Id;
        var orderRegistered = context.Event;

        logger.LogInformation("[Risk/OrderRegistered] : order id = '{OrderId}' / customer name = '{CustomerName}' / amount = {Amount}", orderId, orderRegistered.CustomerName, orderRegistered.Amount);

        await workSimulator.SimulateAsync("assess-risk", cancellationToken);

        var score = Random.Shared.Next(1, 100);
        var detail = $"Risk score {score} ({(score < 60 ? "low" : score < 85 ? "medium" : "high")})";

        await projectionResultRepository.SaveAsync(new()
        {
            OrderId = orderId,
            ProjectionName = OrderProjections.Risk,
            CompletedAt = DateTimeOffset.UtcNow,
            Detail = detail
        }, cancellationToken);

        // The projection's span, started by `Shuttle.Recall.OpenTelemetry`, is available from the middleware context's features.
        context.MiddlewareContext.Features.Get<CompositeActivityFeature>()?.Activity.SetTag("orders.projection.detail", detail);

        OrdersTelemetry.ProjectionLag.Record((DateTimeOffset.UtcNow - context.EventEnvelope.RecordedAt).TotalMilliseconds, new KeyValuePair<string, object?>("orders.projection", OrderProjections.Risk));

        logger.LogInformation("[Risk/Completed] : order id = '{OrderId}' / detail = '{Detail}'", orderId, detail);
    }
}
