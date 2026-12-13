namespace Orders.Data;

/// <summary>
///     The names of the three projections, each hosted by its own server, that process an order's events.
/// </summary>
public static class OrderProjections
{
    public const string Fulfilment = "order-fulfilment";
    public const string Risk = "order-risk";
    public const string Summary = "order-summary";

    public static IReadOnlyList<string> Names { get; } = [Summary, Risk, Fulfilment];
}
