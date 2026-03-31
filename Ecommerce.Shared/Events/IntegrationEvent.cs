namespace Ecommerce.Shared.Events;

public abstract class IntegrationEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public string EventType => GetType().Name;
}

public sealed class OrderPlacedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid ProductId { get; init; }
    public int Quantity { get; init; }
    public decimal TotalAmount { get; init; }
    public string CustomerEmail { get; init; } = string.Empty;
}

public sealed class PaymentCompletedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid PaymentId { get; init; }
    public decimal Amount { get; init; }
    public bool IsSuccessful { get; init; }
}

public sealed class InventoryReservedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public Guid ProductId { get; init; }
    public int Quantity { get; init; }
    public bool IsReserved { get; init; }
}

public sealed class OrderFailedEvent : IntegrationEvent
{
    public Guid OrderId { get; init; }
    public string Reason { get; init; } = string.Empty;
}
