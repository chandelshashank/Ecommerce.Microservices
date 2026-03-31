using Ecommerce.Services.Order.Models;

namespace Ecommerce.Services.Order.Repositories;

public interface IOrderRepository
{
    Task<OrderEntity?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IEnumerable<OrderEntity>> GetAllAsync(CancellationToken ct = default);
    Task<IEnumerable<OrderEntity>> GetByCustomerEmailAsync(string email, CancellationToken ct = default);
    Task<OrderEntity> AddAsync(OrderEntity entity, CancellationToken ct = default);
    Task UpdateAsync(OrderEntity entity, CancellationToken ct = default);
}
