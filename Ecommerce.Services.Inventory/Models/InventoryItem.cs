using System.ComponentModel.DataAnnotations;

namespace Ecommerce.Services.Inventory.Models;

// ─────────────────────────────────────────────────────────────────────────────
// PATTERN: Optimistic Concurrency Control (OCC)
// ─────────────────────────────────────────────────────────────────────────────
// The RowVersion property is a SQL Server ROWVERSION/TIMESTAMP column.
// EF Core checks this value in every UPDATE's WHERE clause.
// If another transaction modified the row between our read and write,
// the WHERE clause won't match and EF throws DbUpdateConcurrencyException.
// This prevents two simultaneous ReserveStock calls from over-committing stock.
// ─────────────────────────────────────────────────────────────────────────────

public class InventoryItem
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }

    [Range(0, int.MaxValue)]
    public int Quantity { get; set; }

    [MaxLength(200)]
    public string Warehouse { get; set; } = "Default";

    public int ReservedQuantity { get; set; }
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// EF Core concurrency token — auto-incremented by SQL Server on every UPDATE.
    /// Used for optimistic concurrency: if two transactions read the same row,
    /// the second UPDATE will fail with DbUpdateConcurrencyException.
    /// </summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = null!;
}

public class InventoryTransaction
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ProductId { get; set; }
    public Guid? OrderId { get; set; }
    public int QuantityChange { get; set; }

    [MaxLength(50)]
    public string TransactionType { get; set; } = string.Empty; // Reserve, Release, Restock

    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
