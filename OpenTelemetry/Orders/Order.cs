using Orders.Events.v1;
using Shuttle.Contract;

namespace Orders;

public class Order(Guid id)
{
    public decimal Amount { get; private set; }
    public string CustomerName { get; private set; } = string.Empty;
    public Guid Id { get; } = id;
    public bool IsRegistered { get; private set; }
    public DateTimeOffset RegisteredAt { get; private set; }

    private OrderRegistered On(OrderRegistered orderRegistered)
    {
        Guard.AgainstNull(orderRegistered);

        Amount = orderRegistered.Amount;
        CustomerName = orderRegistered.CustomerName;
        RegisteredAt = orderRegistered.RegisteredAt;
        IsRegistered = true;

        return orderRegistered;
    }

    public OrderRegistered Register(string customerName, decimal amount)
    {
        if (IsRegistered)
        {
            throw new InvalidOperationException($"Order '{Id}' has already been registered.");
        }

        if (amount <= 0)
        {
            throw new ArgumentException($"Argument '{nameof(amount)}' must be greater than zero.", nameof(amount));
        }

        return On(new()
        {
            Amount = amount,
            CustomerName = Guard.AgainstEmpty(customerName),
            RegisteredAt = DateTimeOffset.UtcNow
        });
    }
}
