using Ecommerce.Services.Inventory.Data;
using Ecommerce.Services.Inventory.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Inventory.Repositories;

public class InventoryRepository : IInventoryRepository
{
    private readonly InventoryDbContext _context;

    public InventoryRepository(InventoryDbContext context)
    {
        _context = context;
    }

    public async Task<InventoryItem?> GetByProductIdAsync(Guid productId, CancellationToken ct = default)
    {
        return await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId, ct);
    }

    public async Task<IEnumerable<InventoryItem>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.InventoryItems.AsNoTracking().ToListAsync(ct);
    }

    public async Task UpdateAsync(InventoryItem item, CancellationToken ct = default)
    {
        item.LastUpdated = DateTime.UtcNow;
        _context.InventoryItems.Update(item);
        await _context.SaveChangesAsync(ct);
    }

    public async Task AddTransactionAsync(InventoryTransaction transaction, CancellationToken ct = default)
    {
        _context.InventoryTransactions.Add(transaction);
        await _context.SaveChangesAsync(ct);
    }
}
