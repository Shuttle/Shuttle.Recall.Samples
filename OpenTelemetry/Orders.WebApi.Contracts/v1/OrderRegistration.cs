namespace Orders.WebApi.Contracts.v1;

public class OrderRegistration
{
    public Guid Id { get; set; }
    public string TraceId { get; set; } = string.Empty;
}
