using System.Diagnostics;
using Asp.Versioning;
using Asp.Versioning.Builder;
using Orders.Data;
using Orders.Hosting;
using Orders.WebApi.Contracts.v1;
using Shuttle.Recall;

namespace Orders.WebApi.Endpoints;

public static class OrderEndpoints
{
    extension(WebApplication app)
    {
        public WebApplication MapOrderEndpoints(ApiVersionSet versionSet)
        {
            var apiVersion1 = new ApiVersion(1, 0);

            app.MapPost("/v{version:apiVersion}/orders", async (RegisterOrder model, IEventStore eventStore, ILogger<RegisterOrder> logger, CancellationToken cancellationToken) =>
                {
                    if (string.IsNullOrWhiteSpace(model.CustomerName) || model.Amount <= 0)
                    {
                        return Results.BadRequest("A customer name and an amount greater than zero are required.");
                    }

                    var orderId = Guid.NewGuid();
                    var activity = Activity.Current;

                    // Baggage on the current activity is written to the event envelope headers by Recall's
                    // `TraceContextMiddleware`, so it travels with the trace context to every projection.
                    activity?.SetTag("orders.order_id", orderId.ToString());
                    activity?.AddBaggage("orders.order_id", orderId.ToString());

                    var order = new Order(orderId);
                    var stream = await eventStore.GetAsync(orderId, cancellationToken: cancellationToken);

                    stream.Add(order.Register(model.CustomerName, model.Amount));

                    await eventStore.SaveAsync(stream, cancellationToken);

                    OrdersTelemetry.OrdersRegistered.Add(1);

                    logger.LogInformation("[order-registered] : order id = '{OrderId}' / customer name = '{CustomerName}' / amount = {Amount}", orderId, model.CustomerName, model.Amount);

                    return Results.Accepted($"/v1/orders/{orderId}", new OrderRegistration
                    {
                        Id = orderId,
                        TraceId = activity?.TraceId.ToHexString() ?? string.Empty
                    });
                })
                .Produces<OrderRegistration>(StatusCodes.Status202Accepted)
                .Produces(StatusCodes.Status400BadRequest)
                .WithApiVersionSet(versionSet)
                .MapToApiVersion(apiVersion1);

            app.MapGet("/v{version:apiVersion}/orders/{id:guid}", async (Guid id, IEventStore eventStore, IProjectionResultQuery projectionResultQuery, IOrderCompletionRecorder orderCompletionRecorder, CancellationToken cancellationToken) =>
                {
                    var stream = await eventStore.GetAsync(id, cancellationToken: cancellationToken);

                    if (stream.IsEmpty)
                    {
                        return Results.NotFound();
                    }

                    var order = new Order(id);

                    stream.Apply(order);

                    var projectionResults = (await projectionResultQuery.SearchAsync(id, cancellationToken)).ToList();

                    var result = new Contracts.v1.Order
                    {
                        Id = id,
                        Amount = order.Amount,
                        CustomerName = order.CustomerName,
                        RegisteredAt = order.RegisteredAt,
                        Projections = OrderProjections.Names
                            .Select(name =>
                            {
                                var projectionResult = projectionResults.FirstOrDefault(item => item.ProjectionName == name);

                                return new Contracts.v1.Order.Projection
                                {
                                    Name = name,
                                    CompletedAt = projectionResult?.CompletedAt,
                                    Detail = projectionResult?.Detail ?? string.Empty
                                };
                            })
                            .ToList()
                    };

                    if (result.Projections.All(item => item.CompletedAt.HasValue))
                    {
                        result.Status = "Completed";
                        result.CompletedAt = result.Projections.Max(item => item.CompletedAt);
                        result.DurationMilliseconds = (result.CompletedAt!.Value - order.RegisteredAt).TotalMilliseconds;

                        orderCompletionRecorder.Completed(id, result.DurationMilliseconds.Value);
                    }
                    else
                    {
                        result.Status = "Processing";
                    }

                    return Results.Ok(result);
                })
                .Produces<Contracts.v1.Order>()
                .Produces(StatusCodes.Status404NotFound)
                .WithApiVersionSet(versionSet)
                .MapToApiVersion(apiVersion1);

            return app;
        }
    }
}
