using System.ComponentModel.DataAnnotations;

namespace Ecommerce.Services.Order.Models;

public class OrderEntity
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(0.01, double.MaxValue)]
    public decimal TotalAmount { get; set; }

    [Required, MaxLength(200)]
    public string CustomerEmail { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Status { get; set; } = OrderStatuses.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    /// <summary>EF Core optimistic concurrency token — prevents lost updates.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;
}

public static class OrderStatuses
{
    public const string Pending = "Pending";
    public const string InventoryReserved = "InventoryReserved";
    public const string PaymentProcessing = "PaymentProcessing";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}
