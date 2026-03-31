using Ecommerce.Services.Product.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Product.Data;

public class ProductDbContext : DbContext
{
    public ProductDbContext(DbContextOptions<ProductDbContext> options) : base(options) { }

    public DbSet<ProductEntity> Products => Set<ProductEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductEntity>(entity =>
        {
            entity.HasIndex(e => e.Name);
            entity.Property(e => e.Price).HasColumnType("decimal(18,2)");
            entity.HasQueryFilter(e => e.IsActive);

            // Configure the RowVersion column as a concurrency token.
            // EF Core uses this to detect conflicting updates (optimistic concurrency).
            entity.Property(e => e.RowVersion)
                  .IsRowVersion();

            // Seed data uses anonymous types so EF doesn't try to set RowVersion
            // (the database generates it automatically).
            entity.HasData(
                new ProductEntity
                {
                    Id = Guid.Parse("a1b2c3d4-0001-0001-0001-000000000001"),
                    Name = "Smartphone Pro Max",
                    Description = "Latest flagship smartphone with 256GB storage",
                    Price = 79999.00m,
                    StockQuantity = 150,
                    CreatedAt = DateTime.UtcNow
                },
                new ProductEntity
                {
                    Id = Guid.Parse("a1b2c3d4-0001-0001-0001-000000000002"),
                    Name = "Wireless Earbuds",
                    Description = "Noise cancelling true wireless earbuds",
                    Price = 4999.00m,
                    StockQuantity = 500,
                    CreatedAt = DateTime.UtcNow
                },
                new ProductEntity
                {
                    Id = Guid.Parse("a1b2c3d4-0001-0001-0001-000000000003"),
                    Name = "Laptop Ultra Slim",
                    Description = "14 inch ultra slim laptop, 16GB RAM, 512GB SSD",
                    Price = 64999.00m,
                    StockQuantity = 75,
                    CreatedAt = DateTime.UtcNow
                }
            );
        });
    }
}
