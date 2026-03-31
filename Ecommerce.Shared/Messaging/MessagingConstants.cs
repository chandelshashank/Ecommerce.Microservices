namespace Ecommerce.Shared.Messaging;

public static class MessagingConstants
{
    public const string EcommerceExchange = "ecommerce.exchange";

    public static class RoutingKeys
    {
        public const string OrderPlaced = "order.placed";
        public const string PaymentCompleted = "payment.completed";
        public const string InventoryReserved = "inventory.reserved";
        public const string OrderFailed = "order.failed";
    }

    public static class Queues
    {
        public const string InventoryReservation = "inventory.reservation.queue";
        public const string PaymentProcessing = "payment.processing.queue";
        public const string OrderCompletion = "order.completion.queue";
        public const string OrderFailure = "order.failure.queue";
    }
}
