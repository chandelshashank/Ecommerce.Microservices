using Ecommerce.Services.Order.Models;
using Ecommerce.Services.Order.Services;
using Ecommerce.Shared.Events;
using Ecommerce.Shared.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Ecommerce.Services.Order.Consumers;

/// <summary>
/// Consumes PaymentCompleted events to finalize orders.
/// </summary>
public class PaymentCompletedConsumer : RabbitMqConsumerBase<PaymentCompletedEvent>
{
    protected override string Exchange => MessagingConstants.EcommerceExchange;
    protected override string Queue => MessagingConstants.Queues.OrderCompletion;
    protected override string RoutingKey => MessagingConstants.RoutingKeys.PaymentCompleted;

    public PaymentCompletedConsumer(
        IConnection connection,
        ILogger<PaymentCompletedConsumer> logger,
        IServiceScopeFactory scopeFactory)
        : base(connection, logger, scopeFactory)
    {
    }

    protected override async Task HandleAsync(PaymentCompletedEvent message, IServiceProvider serviceProvider, CancellationToken ct)
    {
        var orderService = serviceProvider.GetRequiredService<IOrderService>();

        if (message.IsSuccessful)
        {
            await orderService.UpdateStatusAsync(message.OrderId, OrderStatuses.Completed, ct);
        }
        else
        {
            await orderService.UpdateStatusAsync(message.OrderId, OrderStatuses.Failed, ct);
        }
    }
}

/// <summary>
/// Consumes OrderFailed events (e.g., inventory reservation failure) to mark orders as failed.
/// </summary>
public class OrderFailedConsumer : RabbitMqConsumerBase<OrderFailedEvent>
{
    protected override string Exchange => MessagingConstants.EcommerceExchange;
    protected override string Queue => MessagingConstants.Queues.OrderFailure;
    protected override string RoutingKey => MessagingConstants.RoutingKeys.OrderFailed;

    public OrderFailedConsumer(
        IConnection connection,
        ILogger<OrderFailedConsumer> logger,
        IServiceScopeFactory scopeFactory)
        : base(connection, logger, scopeFactory)
    {
    }

    protected override async Task HandleAsync(OrderFailedEvent message, IServiceProvider serviceProvider, CancellationToken ct)
    {
        var orderService = serviceProvider.GetRequiredService<IOrderService>();
        await orderService.UpdateStatusAsync(message.OrderId, OrderStatuses.Failed, ct);
    }
}
