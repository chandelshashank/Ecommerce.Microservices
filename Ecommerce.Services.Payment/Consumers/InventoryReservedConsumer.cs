using Ecommerce.Services.Payment.Services;
using Ecommerce.Shared.DTOs;
using Ecommerce.Shared.Events;
using Ecommerce.Shared.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Ecommerce.Services.Payment.Consumers;

/// <summary>
/// Consumes InventoryReserved events. If inventory was reserved successfully, processes payment.
/// If not, publishes OrderFailed event.
/// </summary>
public class InventoryReservedConsumer : RabbitMqConsumerBase<InventoryReservedEvent>
{
    protected override string Exchange => MessagingConstants.EcommerceExchange;
    protected override string Queue => MessagingConstants.Queues.PaymentProcessing;
    protected override string RoutingKey => MessagingConstants.RoutingKeys.InventoryReserved;

    public InventoryReservedConsumer(
        IConnection connection,
        ILogger<InventoryReservedConsumer> logger,
        IServiceScopeFactory scopeFactory)
        : base(connection, logger, scopeFactory)
    {
    }

    protected override async Task HandleAsync(InventoryReservedEvent message, IServiceProvider serviceProvider, CancellationToken ct)
    {
        if (!message.IsReserved)
        {
            // Inventory reservation failed → publish order failure
            var publisher = serviceProvider.GetRequiredService<IRabbitMqPublisher>();
            await publisher.PublishAsync(
                MessagingConstants.EcommerceExchange,
                MessagingConstants.RoutingKeys.OrderFailed,
                new OrderFailedEvent
                {
                    OrderId = message.OrderId,
                    Reason = $"Insufficient inventory for product {message.ProductId}"
                });
            return;
        }

        // Inventory reserved → process payment
        var paymentService = serviceProvider.GetRequiredService<IPaymentService>();
        await paymentService.ProcessPaymentAsync(new ProcessPaymentDto(message.OrderId, 0, string.Empty), ct);
    }
}
