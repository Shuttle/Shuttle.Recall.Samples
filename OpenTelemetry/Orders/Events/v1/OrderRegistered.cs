namespace Orders.Events.v1;

public class OrderRegistered
{
    public decimal Amount { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTimeOffset RegisteredAt { get; set; }
}
