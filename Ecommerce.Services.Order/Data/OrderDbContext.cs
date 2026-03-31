using Ecommerce.Services.Order.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Order.Data;

public class OrderDbContext : IdentityDbContext<AppUser>
{
    public OrderDbContext(DbContextOptions<OrderDbContext> options) : base(options) { }

    public DbSet<OrderEntity> Orders => Set<OrderEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OrderEntity>(entity =>
        {
            entity.HasIndex(e => e.CustomerEmail);
            entity.HasIndex(e => e.Status);
            entity.Property(e => e.TotalAmount).HasColumnType("decimal(18,2)");

            // Optimistic concurrency token — prevents lost updates when two
            // requests try to modify the same order simultaneously.
            entity.Property(e => e.RowVersion)
                  .IsRowVersion();
        });
    }
}
