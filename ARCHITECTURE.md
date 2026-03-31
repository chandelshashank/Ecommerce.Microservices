# Ecommerce Microservices Architecture

> A .NET 8 microservice e-commerce system demonstrating distributed systems patterns
> including Choreography Saga, DLQ, Circuit Breaker, Optimistic Concurrency, and more.

## Design Diagram

```mermaid
flowchart TB
    subgraph Frontend
        Angular[Angular 16 SPA]
    end

    subgraph Gateway
        Ocelot[API Gateway - Ocelot\nJWT + CORS + Rate Limiting]
    end

    subgraph Services
        Product[Product Service\n.NET 8 + EF Core + Redis Cache]
        Inventory[Inventory Service\n.NET 8 + EF Core + Redis Cache\nOptimistic Concurrency]
        Order[Order Service\n.NET 8 + EF Core + Identity\nCache Fallback]
        Payment[Payment Service\n.NET 8 + EF Core]
    end

    subgraph Messaging
        MQ[(RabbitMQ\nTopic Exchange\nPublisher Confirms)]
        DLQ[(Dead Letter Queues)]
    end

    subgraph Data
        ProductDb[(Product DB\nSQL Server)]
        InventoryDb[(Inventory DB\nSQL Server)]
        OrderDb[(Order DB\nSQL Server + Identity)]
        PaymentDb[(Payment DB\nSQL Server)]
        Redis[(Redis Cache)]
    end

    subgraph Observability
        Monitor[Azure Monitor / CloudWatch\nStructured Logging]
    end

    Angular -->|HTTP + JWT Bearer| Ocelot
    Ocelot --> Product
    Ocelot --> Inventory
    Ocelot --> Order
    Ocelot --> Payment

    Order -->|1. OrderPlacedEvent| MQ
    MQ -->|2. consume| Inventory
    Inventory -->|3. InventoryReservedEvent| MQ
    MQ -->|4. consume| Payment
    Payment -->|5. PaymentCompletedEvent| MQ
    MQ -->|6. consume| Order
    Order -->|7. OrderFailedEvent| MQ
    MQ -->|8. compensate| Inventory

    MQ -.->|poison messages| DLQ

    Product --> ProductDb
    Inventory --> InventoryDb
    Order --> OrderDb
    Payment --> PaymentDb
    Product -.-> Redis
    Inventory -.-> Redis
    Order -.-> Redis

    Product -.-> Monitor
    Inventory -.-> Monitor
    Order -.-> Monitor
    Payment -.-> Monitor
    Ocelot -.-> Monitor
```

## Saga Flow

```
Place Order → Reserve Inventory → Process Payment → Complete Order
                                                        │
                                               (if failed)
                                                        ▼
                                              Release Inventory
                                             (compensation step)
```

## Service Responsibilities

| Service | Port | Responsibility |
|---------|------|----------------|
| `Ecommerce.ApiGateway` | 5000 | Single entry point — Ocelot routing, JWT validation, CORS |
| `Ecommerce.Services.Product` | 5001 | Product catalog, pricing, Redis cache |
| `Ecommerce.Services.Inventory` | 5002 | Stock reservation, optimistic concurrency, saga events |
| `Ecommerce.Services.Order` | 5003 | Order placement, Identity/Auth, saga orchestration |
| `Ecommerce.Services.Payment` | 5004 | Payment processing, saga events |
| `Ecommerce.Shared` | — | DTOs, RabbitMQ helpers, Polly policies, caching, auth, logging |

## Patterns Used

| Pattern | Where | Purpose |
|---------|-------|---------|
| Repository | All services | Abstract data access behind interfaces |
| Cache-Aside | Product, Inventory | Read from Redis first, fall back to DB |
| Choreography Saga | Order→Inventory→Payment→Order | Distributed transaction without orchestrator |
| Dead-Letter Queue | All consumers | Poison message isolation for later inspection |
| Retry + Jitter | HTTP calls, RabbitMQ publisher, consumers | Transient failure recovery |
| Circuit Breaker | HTTP calls (Polly) | Prevent cascade failure |
| Rate Limiting | API Gateway | Protect during traffic spikes |
| Optimistic Concurrency | All entities (RowVersion) | Prevent lost updates in concurrent transactions |
| Publisher Confirms | RabbitMQ publisher | At-least-once delivery guarantee |
| Competing Consumer | All consumers | Horizontal scaling of message processing |
| API Gateway | Ocelot | Single entry point, cross-cutting concerns |

## Communication Patterns

- **Synchronous**: Order Service → Product Service via `HttpClient` + Polly resilience pipeline
- **Asynchronous**: Services publish/consume events via RabbitMQ topic exchange
- **Fallback**: If Product Service is down, Order Service uses Redis cached product data

## Quick Start

1. Start RabbitMQ: `docker run -d -p 5672:5672 -p 15672:15672 rabbitmq:3-management`
2. Start Redis: `docker run -d -p 6379:6379 redis:7-alpine`
3. Update SQL Server connection strings in each `appsettings.json`
4. In Visual Studio, set multiple startup projects (all 5 services)
5. Run the solution — Gateway is at `http://localhost:5000`

## API Endpoints (via Gateway)

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| POST | `/api/auth/register` | — | Register a new user |
| POST | `/api/auth/login` | — | Login and receive JWT |
| GET | `/api/products` | — | Browse product catalog |
| GET | `/api/products/{id}` | — | Product details |
| GET | `/api/inventory` | JWT | View stock levels |
| POST | `/api/orders` | JWT | Place an order (triggers saga) |
| GET | `/api/orders` | JWT | View your orders |
| GET | `/api/payments` | JWT | View payment records |

## Documentation

- **[FLOW_DOCUMENTATION.md](FLOW_DOCUMENTATION.md)** — Detailed explanation of every pattern with diagrams
- **[DEPLOYMENT.md](DEPLOYMENT.md)** — AWS ECS Fargate & Azure Container Apps deployment guide

## Notes

- EF Core is pinned to 8.0.11 for .NET 8 compatibility
- Angular frontend was scaffolded manually (run `npm install` to restore)
- All entities use `[Timestamp] RowVersion` for optimistic concurrency
- Secrets should be stored in Azure Key Vault or AWS Secrets Manager in production
