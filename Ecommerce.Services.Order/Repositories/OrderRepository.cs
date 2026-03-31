using Ecommerce.Services.Order.Data;
using Ecommerce.Services.Order.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Order.Repositories;

public class OrderRepository : IOrderRepository
{
    private readonly OrderDbContext _context;

    public OrderRepository(OrderDbContext context)
    {
        _context = context;
    }

    public async Task<OrderEntity?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Orders.FindAsync(new object[] { id }, ct);
    }

    public async Task<IEnumerable<OrderEntity>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.Orders.AsNoTracking().OrderByDescending(o => o.CreatedAt).ToListAsync(ct);
    }

    public async Task<IEnumerable<OrderEntity>> GetByCustomerEmailAsync(string email, CancellationToken ct = default)
    {
        return await _context.Orders.AsNoTracking()
            .Where(o => o.CustomerEmail == email)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<OrderEntity> AddAsync(OrderEntity entity, CancellationToken ct = default)
    {
        _context.Orders.Add(entity);
        await _context.SaveChangesAsync(ct);
        return entity;
    }

    public async Task UpdateAsync(OrderEntity entity, CancellationToken ct = default)
    {
        entity.UpdatedAt = DateTime.UtcNow;
        _context.Orders.Update(entity);
        await _context.SaveChangesAsync(ct);
    }
}
