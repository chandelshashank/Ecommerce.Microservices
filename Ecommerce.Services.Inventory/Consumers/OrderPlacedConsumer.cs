using Ecommerce.Services.Inventory.Services;
using Ecommerce.Shared.Events;
using Ecommerce.Shared.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Ecommerce.Services.Inventory.Consumers;

public class OrderPlacedConsumer : RabbitMqConsumerBase<OrderPlacedEvent>
{
    protected override string Exchange => MessagingConstants.EcommerceExchange;
    protected override string Queue => MessagingConstants.Queues.InventoryReservation;
    protected override string RoutingKey => MessagingConstants.RoutingKeys.OrderPlaced;

    public OrderPlacedConsumer(
        IConnection connection,
        ILogger<OrderPlacedConsumer> logger,
        IServiceScopeFactory scopeFactory)
        : base(connection, logger, scopeFactory)
    {
    }

    protected override async Task HandleAsync(OrderPlacedEvent message, IServiceProvider serviceProvider, CancellationToken ct)
    {
        var inventoryService = serviceProvider.GetRequiredService<IInventoryService>();
        await inventoryService.ReserveStockAsync(message.ProductId, message.OrderId, message.Quantity, ct);
    }
}
