using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Ecommerce.Shared.Messaging;

// ─────────────────────────────────────────────────────────────────────────────
// PATTERN: Competing-Consumer with DLQ + Retry Headers
// ─────────────────────────────────────────────────────────────────────────────
// Each consumer runs as a BackgroundService (long-running hosted service).
//
// Message lifecycle:
//   1. Message arrives in the main queue.
//   2. Consumer deserialises and calls HandleAsync (implemented by subclass).
//   3. If HandleAsync succeeds → message is ACK'd (removed from queue).
//   4. If HandleAsync throws:
//      a. Retry count < MaxRetryCount → message is re-published with an
//         incremented "x-retry-count" header (manual retry with back-off).
//      b. Retry count ≥ MaxRetryCount → message is NACK'd without requeue
//         so the broker routes it to the Dead-Letter Queue (DLQ).
//
// DLQ allows operations teams to inspect / replay failed messages later.
//
// QoS prefetch = 10 means each consumer grabs 10 unacked messages at a time,
// enabling parallel processing without overloading the service.
// ─────────────────────────────────────────────────────────────────────────────

public abstract class RabbitMqConsumerBase<TMessage> : BackgroundService
{
    private readonly IConnection _connection;
    private readonly ILogger _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private IModel? _channel;

    /// <summary>Exchange name — all services share "ecommerce.exchange".</summary>
    protected abstract string Exchange { get; }

    /// <summary>Queue name — unique per consumer type (e.g. "inventory.reservation.queue").</summary>
    protected abstract string Queue { get; }

    /// <summary>Routing key — determines which messages this consumer receives.</summary>
    protected abstract string RoutingKey { get; }

    /// <summary>How many times a failed message is retried before going to the DLQ.</summary>
    protected virtual int MaxRetryCount => 3;

    /// <summary>Delay between retries (with exponential multiplier per attempt).</summary>
    protected virtual TimeSpan RetryBaseDelay => TimeSpan.FromSeconds(2);

    protected RabbitMqConsumerBase(
        IConnection connection,
        ILogger logger,
        IServiceScopeFactory scopeFactory)
    {
        _connection = connection;
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _channel = _connection.CreateModel();

        // ── Step 1: Declare the main topic exchange ──
        // Topic exchanges route messages to queues based on routing key patterns.
        _channel.ExchangeDeclare(Exchange, ExchangeType.Topic, durable: true);

        // ── Step 2: Declare the Dead-Letter Queue (DLQ) infrastructure ──
        // When a message exceeds MaxRetryCount, NACK sends it here for later inspection.
        var dlqExchange = $"{Exchange}.dlq";
        var dlqQueue = $"{Queue}.dlq";
        _channel.ExchangeDeclare(dlqExchange, ExchangeType.Topic, durable: true);
        _channel.QueueDeclare(dlqQueue, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(dlqQueue, dlqExchange, RoutingKey);

        // ── Step 3: Declare the main queue with DLQ binding ──
        // The "x-dead-letter-exchange" argument tells RabbitMQ where to send NACK'd messages.
        var args = new Dictionary<string, object>
        {
            { "x-dead-letter-exchange", dlqExchange },
            { "x-dead-letter-routing-key", RoutingKey }
        };
        _channel.QueueDeclare(Queue, durable: true, exclusive: false, autoDelete: false, arguments: args);
        _channel.QueueBind(Queue, Exchange, RoutingKey);

        // ── Step 4: Set QoS (Quality of Service) ──
        // prefetchCount=10 means the broker delivers at most 10 unacknowledged messages
        // to this consumer at a time — this provides backpressure.
        _channel.BasicQos(prefetchSize: 0, prefetchCount: 10, global: false);

        // ── Step 5: Wire up the async consumer ──
        var consumer = new EventingBasicConsumer(_channel);
        consumer.Received += async (_, ea) =>
        {
            var body = Encoding.UTF8.GetString(ea.Body.ToArray());
            var retryCount = GetRetryCount(ea.BasicProperties);

            _logger.LogInformation(
                "Received message on {Queue} (Attempt {Attempt}/{MaxRetry}, DeliveryTag={Tag})",
                Queue, retryCount + 1, MaxRetryCount, ea.DeliveryTag);

            try
            {
                // Deserialize the JSON payload into the strongly-typed message
                var message = JsonSerializer.Deserialize<TMessage>(body);
                if (message is null)
                {
                    _logger.LogWarning("Failed to deserialize message on {Queue}. Sending to DLQ.", Queue);
                    _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                // Create a new DI scope — each message is processed in its own scope
                // so scoped services (DbContext, repositories) are fresh and isolated.
                using var scope = _scopeFactory.CreateScope();
                await HandleAsync(message, scope.ServiceProvider, stoppingToken);

                // If we reach here the handler succeeded — acknowledge the message
                _channel.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Error processing message on {Queue}. Retry {RetryCount}/{MaxRetry}",
                    Queue, retryCount, MaxRetryCount);

                if (retryCount >= MaxRetryCount)
                {
                    // ── Poison message: exceeded max retries → route to DLQ ──
                    _logger.LogWarning(
                        "Max retries ({MaxRetry}) exceeded for message on {Queue}. Sending to DLQ.",
                        MaxRetryCount, Queue);
                    _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
                }
                else
                {
                    // ── Retry: re-publish with incremented retry header ──
                    // We ACK the original message (so it's removed from the queue)
                    // and publish a new copy with an incremented x-retry-count header.
                    var props = _channel.CreateBasicProperties();
                    props.Headers = new Dictionary<string, object>(
                        ea.BasicProperties.Headers ?? new Dictionary<string, object>())
                    {
                        ["x-retry-count"] = retryCount + 1
                    };
                    props.ContentType = "application/json";
                    props.DeliveryMode = 2; // persistent

                    _channel.BasicAck(ea.DeliveryTag, multiple: false);

                    // Optional: add a delay before retrying (simple approach — in production
                    // consider a delayed-message exchange plugin for true delayed redelivery)
                    var delay = RetryBaseDelay * Math.Pow(2, retryCount);
                    await Task.Delay(delay, stoppingToken);

                    _channel.BasicPublish(Exchange, RoutingKey, props, ea.Body.ToArray());

                    _logger.LogInformation(
                        "Re-published message to {Queue} for retry #{NextRetry} after {Delay}ms",
                        Queue, retryCount + 1, delay.TotalMilliseconds);
                }
            }
        };

        // autoAck: false means we manually ACK/NACK after processing
        _channel.BasicConsume(Queue, autoAck: false, consumer);
        _logger.LogInformation("Started consuming on queue {Queue} (MaxRetry={MaxRetry})", Queue, MaxRetryCount);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Override this in each consumer to process the deserialized message.
    /// Throwing an exception here triggers the retry/DLQ mechanism.
    /// </summary>
    protected abstract Task HandleAsync(TMessage message, IServiceProvider serviceProvider, CancellationToken ct);

    /// <summary>Reads the x-retry-count header from the message properties.</summary>
    private static int GetRetryCount(IBasicProperties properties)
    {
        if (properties.Headers is not null && properties.Headers.TryGetValue("x-retry-count", out var value))
        {
            return Convert.ToInt32(value);
        }
        return 0;
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        base.Dispose();
    }
}
