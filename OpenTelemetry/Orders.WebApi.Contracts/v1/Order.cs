namespace Orders.WebApi.Contracts.v1;

public class Order
{
    public decimal Amount { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public double? DurationMilliseconds { get; set; }
    public Guid Id { get; set; }
    public List<Projection> Projections { get; set; } = [];
    public DateTimeOffset RegisteredAt { get; set; }
    public string Status { get; set; } = string.Empty;

    public class Projection
    {
        public DateTimeOffset? CompletedAt { get; set; }
        public string Detail { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
}
