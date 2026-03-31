using Ecommerce.Services.Payment.Models;
using Ecommerce.Services.Payment.Repositories;
using Ecommerce.Shared.DTOs;
using Ecommerce.Shared.Events;
using Ecommerce.Shared.Messaging;

namespace Ecommerce.Services.Payment.Services;

public class PaymentService : IPaymentService
{
    private readonly IPaymentRepository _repository;
    private readonly IRabbitMqPublisher _publisher;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        IPaymentRepository repository,
        IRabbitMqPublisher publisher,
        ILogger<PaymentService> logger)
    {
        _repository = repository;
        _publisher = publisher;
        _logger = logger;
    }

    public async Task<PaymentDto> ProcessPaymentAsync(ProcessPaymentDto dto, CancellationToken ct = default)
    {
        var payment = new PaymentEntity
        {
            OrderId = dto.OrderId,
            Amount = dto.Amount,
            CustomerEmail = dto.CustomerEmail,
            Status = PaymentStatuses.Processing,
            TransactionReference = $"TXN-{Guid.NewGuid():N}".ToUpper()[..20]
        };

        await _repository.AddAsync(payment, ct);
        _logger.LogInformation("Payment processing started: {PaymentId} for Order {OrderId}", payment.Id, dto.OrderId);

        // Simulate payment gateway processing
        var isSuccessful = SimulatePaymentGateway(dto.Amount);

        payment.Status = isSuccessful ? PaymentStatuses.Completed : PaymentStatuses.Failed;
        payment.ProcessedAt = DateTime.UtcNow;
        await _repository.UpdateAsync(payment, ct);

        _logger.LogInformation("Payment {PaymentId} for Order {OrderId}: {Status}",
            payment.Id, dto.OrderId, payment.Status);

        // Publish payment result → Order service listens
        await _publisher.PublishAsync(
            MessagingConstants.EcommerceExchange,
            MessagingConstants.RoutingKeys.PaymentCompleted,
            new PaymentCompletedEvent
            {
                OrderId = dto.OrderId,
                PaymentId = payment.Id,
                Amount = dto.Amount,
                IsSuccessful = isSuccessful
            });

        return MapToDto(payment);
    }

    public async Task<PaymentDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var payment = await _repository.GetByIdAsync(id, ct);
        return payment is null ? null : MapToDto(payment);
    }

    public async Task<PaymentDto?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default)
    {
        var payment = await _repository.GetByOrderIdAsync(orderId, ct);
        return payment is null ? null : MapToDto(payment);
    }

    public async Task<IEnumerable<PaymentDto>> GetAllAsync(CancellationToken ct = default)
    {
        var payments = await _repository.GetAllAsync(ct);
        return payments.Select(MapToDto);
    }

    /// <summary>
    /// Simulates a payment gateway. In production, replace with real gateway integration.
    /// Succeeds for amounts under 100,000 to simulate realistic behavior.
    /// </summary>
    private static bool SimulatePaymentGateway(decimal amount)
    {
        return amount <= 100_000m;
    }

    private static PaymentDto MapToDto(PaymentEntity e) =>
        new(e.Id, e.OrderId, e.Amount, e.Status, e.ProcessedAt ?? e.CreatedAt);
}
