using Ecommerce.Services.Payment.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Payment.Data;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options) { }

    public DbSet<PaymentEntity> Payments => Set<PaymentEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PaymentEntity>(entity =>
        {
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.Status);
            entity.Property(e => e.Amount).HasColumnType("decimal(18,2)");

            // Optimistic concurrency token for payment status transitions.
            entity.Property(e => e.RowVersion)
                  .IsRowVersion();
        });
    }
}
