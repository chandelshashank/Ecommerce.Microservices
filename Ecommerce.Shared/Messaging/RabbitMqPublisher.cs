using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Ecommerce.Shared.Messaging;

// ─────────────────────────────────────────────────────────────────────────────
// PATTERN: Publisher with Retry + Confirm + Structured Logging
// ─────────────────────────────────────────────────────────────────────────────
// When RabbitMQ is temporarily unreachable (network blip, broker restart)
// we retry up to 3 times with exponential back-off.
// Publisher-confirms ensure the broker has persisted the message before we
// consider it "sent". If all retries fail the error bubbles up and the caller
// can decide to persist to an Outbox table for later redelivery.
// ─────────────────────────────────────────────────────────────────────────────

public interface IRabbitMqPublisher : IDisposable
{
    /// <summary>
    /// Publishes a message to a RabbitMQ exchange with retry + publisher-confirms.
    /// If the broker is down after all retries, a <see cref="MessagePublishFailedException"/> is thrown.
    /// </summary>
    Task PublishAsync<T>(string exchange, string routingKey, T message, CancellationToken ct = default);
}

public sealed class RabbitMqPublisher : IRabbitMqPublisher
{
    private readonly IConnection _connection;
    private readonly IModel _channel;
    private readonly ILogger<RabbitMqPublisher> _logger;

    // Polly v8 retry pipeline for transient RabbitMQ failures
    private readonly ResiliencePipeline _retryPipeline;

    public RabbitMqPublisher(IConnection connection, ILogger<RabbitMqPublisher> logger)
    {
        _connection = connection;
        _logger = logger;

        // Create a channel with publisher-confirms enabled so we know
        // the broker has persisted each message (at-least-once delivery)
        _channel = _connection.CreateModel();
        _channel.ConfirmSelect();

        // Build a retry pipeline: 3 attempts, exponential back-off, jitter
        _retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(500),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true, // prevents all services retrying at the same instant
                ShouldHandle = new PredicateBuilder()
                    .Handle<BrokerUnreachableException>()
                    .Handle<AlreadyClosedException>()
                    .Handle<TimeoutException>(),
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        args.Outcome.Exception,
                        "RabbitMQ publish retry #{Attempt} — next attempt in {Delay}ms",
                        args.AttemptNumber,
                        args.RetryDelay.TotalMilliseconds);
                    return default;
                }
            })
            .Build();
    }

    public async Task PublishAsync<T>(string exchange, string routingKey, T message, CancellationToken ct = default)
    {
        try
        {
            // Execute inside the retry pipeline so transient failures are retried automatically
            await _retryPipeline.ExecuteAsync(async token =>
            {
                // Step 1: Ensure the exchange exists (idempotent — safe to call every time)
                _channel.ExchangeDeclare(exchange, ExchangeType.Topic, durable: true);

                // Step 2: Serialize the message to JSON
                var json = JsonSerializer.Serialize(message);
                var body = Encoding.UTF8.GetBytes(json);

                // Step 3: Set message properties for durability and traceability
                var props = _channel.CreateBasicProperties();
                props.ContentType = "application/json";
                props.DeliveryMode = 2;                  // persistent — survives broker restarts
                props.MessageId = Guid.NewGuid().ToString();
                props.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                props.Type = typeof(T).Name;             // helps consumers identify the payload type

                // Step 4: Publish and wait for broker acknowledgement
                _channel.BasicPublish(exchange, routingKey, props, body);
                _channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5)); // throws if broker NACKs

                _logger.LogInformation(
                    "Published {MessageType} to {Exchange}/{RoutingKey} (MessageId={MessageId})",
                    typeof(T).Name, exchange, routingKey, props.MessageId);

                await Task.CompletedTask;
            }, ct);
        }
        catch (Exception ex) when (ex is BrokerUnreachableException or AlreadyClosedException or TimeoutException)
        {
            // All retries exhausted — log and throw a domain-specific exception
            // so calling code can persist to the Outbox for later redelivery
            _logger.LogCritical(
                ex,
                "CRITICAL: Failed to publish {MessageType} to {Exchange}/{RoutingKey} after all retries. " +
                "Message should be saved to Outbox for recovery.",
                typeof(T).Name, exchange, routingKey);

            throw new MessagePublishFailedException(
                $"Failed to publish {typeof(T).Name} to {exchange}/{routingKey}", ex);
        }
    }

    public void Dispose()
    {
        _channel?.Dispose();
    }
}

/// <summary>
/// Thrown when a message cannot be delivered to RabbitMQ after all retry attempts.
/// The caller should catch this and persist to an Outbox table for later reprocessing.
/// </summary>
public sealed class MessagePublishFailedException : Exception
{
    public MessagePublishFailedException(string message, Exception inner) : base(message, inner) { }
}
