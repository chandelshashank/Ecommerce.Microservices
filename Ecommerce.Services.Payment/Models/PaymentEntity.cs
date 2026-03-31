using System.ComponentModel.DataAnnotations;

namespace Ecommerce.Services.Payment.Models;

public class PaymentEntity
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    [MaxLength(50)]
    public string Status { get; set; } = PaymentStatuses.Pending;

    [MaxLength(200)]
    public string TransactionReference { get; set; } = string.Empty;

    [MaxLength(200)]
    public string CustomerEmail { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }

    /// <summary>EF Core optimistic concurrency token — prevents lost updates.</summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;
}

public static class PaymentStatuses
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Refunded = "Refunded";
}
