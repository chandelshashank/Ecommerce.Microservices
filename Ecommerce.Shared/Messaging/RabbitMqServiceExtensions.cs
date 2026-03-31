using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Ecommerce.Shared.Messaging;

// ─────────────────────────────────────────────────────────────────────────────
// PATTERN: Connection-Resilient Registration
// ─────────────────────────────────────────────────────────────────────────────
// The IConnection is registered as a singleton because RabbitMQ connections are
// expensive (TCP + AMQP handshake). Channels (IModel) are lightweight and can be
// created per operation.
//
// AutomaticRecoveryEnabled + TopologyRecoveryEnabled ensure that if the TCP
// connection drops (e.g. network partition, broker restart) the client library
// will automatically reconnect and re-declare all exchanges/queues.
// ─────────────────────────────────────────────────────────────────────────────

public static class RabbitMqServiceExtensions
{
    public static IServiceCollection AddRabbitMq(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IConnection>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<RabbitMqPublisher>>();

            var factory = new ConnectionFactory
            {
                HostName = configuration["RabbitMq:Host"] ?? "localhost",
                Port = int.Parse(configuration["RabbitMq:Port"] ?? "5672"),
                UserName = configuration["RabbitMq:Username"] ?? "guest",
                Password = configuration["RabbitMq:Password"] ?? "guest",
                VirtualHost = configuration["RabbitMq:VirtualHost"] ?? "/",

                // ── Connection recovery settings ──
                // If the TCP connection drops, the client automatically reconnects.
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(10),

                // Topology recovery re-declares exchanges, queues, bindings, and consumers
                // after the connection is re-established — so no messages are lost.
                TopologyRecoveryEnabled = true,

                // Heartbeat keeps the connection alive and detects dead peers faster.
                RequestedHeartbeat = TimeSpan.FromSeconds(30),

                // DispatchConsumersAsync = true allows async consumer handlers.
                DispatchConsumersAsync = true,
            };

            logger.LogInformation(
                "Connecting to RabbitMQ at {Host}:{Port} (VHost={VHost}, Recovery=Enabled)",
                factory.HostName, factory.Port, factory.VirtualHost);

            var connection = factory.CreateConnection();

            // Wire up connection-level event handlers for observability
            // ConnectionShutdown is on IConnection — always available
            connection.ConnectionShutdown += (_, args) =>
                logger.LogWarning("RabbitMQ connection SHUTDOWN: {Reason}", args.ReplyText);

            // RecoverySucceeded and ConnectionRecoveryError are only on the
            // concrete AutorecoveringConnection class (RabbitMQ.Client 6.x).
            // We cast safely so these events are wired only when auto-recovery is enabled.
            if (connection is IAutorecoveringConnection autoConn)
            {
                autoConn.RecoverySucceeded += (_, _) =>
                    logger.LogInformation("RabbitMQ connection RECOVERED successfully");

                autoConn.ConnectionRecoveryError += (_, args) =>
                    logger.LogError(args.Exception, "RabbitMQ connection recovery FAILED");
            }

            return connection;
        });

        services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();

        return services;
    }
}
