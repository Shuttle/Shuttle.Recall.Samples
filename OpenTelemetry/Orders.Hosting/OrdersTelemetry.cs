using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Orders.Hosting;

/// <summary>
///     The sample's own `ActivitySource` and `Meter`, used alongside the `Shuttle.Recall` instances exposed by
///     `RecallTelemetry` to add application-level spans and measurements to the same traces and metrics.
/// </summary>
public static class OrdersTelemetry
{
    public const string ActivitySourceName = "Orders";
    public const string MeterName = "Orders";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
    public static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> OrdersRegistered = Meter.CreateCounter<long>("orders.registered", "{order}", "Number of orders registered.");
    public static readonly Counter<long> OrdersCompleted = Meter.CreateCounter<long>("orders.completed", "{order}", "Number of orders that every projection has processed.");
    public static readonly Histogram<double> OrderProcessingDuration = Meter.CreateHistogram<double>("orders.processing.duration", "ms", "Duration from registration until every projection has processed the order.");
    public static readonly Histogram<double> ProjectionLag = Meter.CreateHistogram<double>("orders.projection.lag", "ms", "Duration from when an event was saved until a projection has processed it.");
    public static readonly Histogram<double> WorkDuration = Meter.CreateHistogram<double>("orders.work.duration", "ms", "Duration of the simulated work performed by a projection.");
}
