using Ecommerce.Shared.DTOs;

namespace Ecommerce.Services.Order.Services;

public interface IOrderService
{
    Task<OrderDto> PlaceOrderAsync(CreateOrderDto dto, CancellationToken ct = default);
    Task<OrderDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IEnumerable<OrderDto>> GetAllAsync(CancellationToken ct = default);
    Task UpdateStatusAsync(Guid orderId, string status, CancellationToken ct = default);
}
