namespace Orders.Hosting;

public class TelemetryOptions
{
    public const string SectionName = "Orders:Telemetry";

    /// <summary>
    ///     Root spans with any of these names are dropped by the `IgnoreRootSpanSampler`.  The web-api loads the `Order`
    ///     aggregate each time that the front-end polls an order's status; the polling requests are not traced, so that
    ///     `GetEventStreamMiddleware` span is a root span of its own and would otherwise flood Tempo with single-span traces.
    /// </summary>
    public List<string> IgnoredRootSpanNames { get; set; } = [];

    public int MetricExportIntervalMilliseconds { get; set; } = 10000;
    public string OtlpEndpoint { get; set; } = "http://localhost:4317";
    public string ServiceName { get; set; } = string.Empty;
}
