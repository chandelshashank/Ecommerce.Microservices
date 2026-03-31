using Ecommerce.Services.Payment.Models;

namespace Ecommerce.Services.Payment.Repositories;

public interface IPaymentRepository
{
    Task<PaymentEntity?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<PaymentEntity?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default);
    Task<IEnumerable<PaymentEntity>> GetAllAsync(CancellationToken ct = default);
    Task<PaymentEntity> AddAsync(PaymentEntity entity, CancellationToken ct = default);
    Task UpdateAsync(PaymentEntity entity, CancellationToken ct = default);
}
