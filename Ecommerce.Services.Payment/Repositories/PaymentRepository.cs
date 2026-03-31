using Ecommerce.Services.Payment.Data;
using Ecommerce.Services.Payment.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Payment.Repositories;

public class PaymentRepository : IPaymentRepository
{
    private readonly PaymentDbContext _context;

    public PaymentRepository(PaymentDbContext context)
    {
        _context = context;
    }

    public async Task<PaymentEntity?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Payments.FindAsync(new object[] { id }, ct);
    }

    public async Task<PaymentEntity?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default)
    {
        return await _context.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, ct);
    }

    public async Task<IEnumerable<PaymentEntity>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.Payments.AsNoTracking().OrderByDescending(p => p.CreatedAt).ToListAsync(ct);
    }

    public async Task<PaymentEntity> AddAsync(PaymentEntity entity, CancellationToken ct = default)
    {
        _context.Payments.Add(entity);
        await _context.SaveChangesAsync(ct);
        return entity;
    }

    public async Task UpdateAsync(PaymentEntity entity, CancellationToken ct = default)
    {
        _context.Payments.Update(entity);
        await _context.SaveChangesAsync(ct);
    }
}
