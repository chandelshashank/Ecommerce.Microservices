using Ecommerce.Services.Inventory.Models;

namespace Ecommerce.Services.Inventory.Repositories;

public interface IInventoryRepository
{
    Task<InventoryItem?> GetByProductIdAsync(Guid productId, CancellationToken ct = default);
    Task<IEnumerable<InventoryItem>> GetAllAsync(CancellationToken ct = default);
    Task UpdateAsync(InventoryItem item, CancellationToken ct = default);
    Task AddTransactionAsync(InventoryTransaction transaction, CancellationToken ct = default);
}
