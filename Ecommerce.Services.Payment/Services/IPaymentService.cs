using Ecommerce.Shared.DTOs;

namespace Ecommerce.Services.Payment.Services;

public interface IPaymentService
{
    Task<PaymentDto> ProcessPaymentAsync(ProcessPaymentDto dto, CancellationToken ct = default);
    Task<PaymentDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<PaymentDto?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default);
    Task<IEnumerable<PaymentDto>> GetAllAsync(CancellationToken ct = default);
}
