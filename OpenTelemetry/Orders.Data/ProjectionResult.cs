namespace Orders.Data;

public class ProjectionResult
{
    public DateTimeOffset CompletedAt { get; set; }
    public string Detail { get; set; } = string.Empty;
    public Guid OrderId { get; set; }
    public string ProjectionName { get; set; } = string.Empty;
}
