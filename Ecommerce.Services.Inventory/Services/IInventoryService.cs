using Ecommerce.Shared.DTOs;

namespace Ecommerce.Services.Inventory.Services;

public interface IInventoryService
{
    Task<IEnumerable<InventoryDto>> GetAllAsync(CancellationToken ct = default);
    Task<InventoryDto?> GetByProductIdAsync(Guid productId, CancellationToken ct = default);
    Task<bool> ReserveStockAsync(Guid productId, Guid orderId, int quantity, CancellationToken ct = default);
    Task ReleaseStockAsync(Guid productId, Guid orderId, int quantity, CancellationToken ct = default);
    Task RestockAsync(Guid productId, int quantity, string reason, CancellationToken ct = default);
}
