using Ecommerce.Services.Inventory.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Inventory.Data;

public class InventoryDbContext : DbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options) { }

    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.HasIndex(e => e.ProductId);

            // Optimistic concurrency: EF includes RowVersion in the WHERE clause
            // of UPDATE statements. If another transaction changed the row first,
            // SaveChanges throws DbUpdateConcurrencyException.
            entity.Property(e => e.RowVersion)
                  .IsRowVersion();

            entity.HasData(
                new InventoryItem
                {
                    Id = Guid.Parse("b1b2c3d4-0001-0001-0001-000000000001"),
                    ProductId = Guid.Parse("a1b2c3d4-0001-0001-0001-000000000001"),
                    Quantity = 150,
                    Warehouse = "Mumbai-Central"
                },
                new InventoryItem
                {
                    Id = Guid.Parse("b1b2c3d4-0001-0001-0001-000000000002"),
                    ProductId = Guid.Parse("a1b2c3d4-0001-0001-0001-000000000002"),
                    Quantity = 500,
                    Warehouse = "Delhi-North"
                },
                new InventoryItem
                {
                    Id = Guid.Parse("b1b2c3d4-0001-0001-0001-000000000003"),
                    ProductId = Guid.Parse("a1b2c3d4-0001-0001-0001-000000000003"),
                    Quantity = 75,
                    Warehouse = "Bangalore-Tech"
                }
            );
        });

        modelBuilder.Entity<InventoryTransaction>(entity =>
        {
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.OrderId);
        });
    }
}
