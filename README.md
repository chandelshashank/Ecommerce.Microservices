# 🛒 Ecommerce Microservices — .NET 8 Demo

A production-grade **event-driven microservices** e-commerce system built with .NET 8,
RabbitMQ, Redis, Entity Framework Core, and Angular 16. Designed to demonstrate
distributed systems patterns for learning and portfolio purposes.

---

## ✨ Key Features

- **Choreography Saga** — distributed transactions across Order → Inventory → Payment
- **RabbitMQ** messaging with Dead-Letter Queues, publisher confirms, and retry
- **Polly v8** resilience — retry with jitter, circuit breaker, timeouts
- **Redis** cache-aside pattern for high-read endpoints
- **EF Core** optimistic concurrency with `[Timestamp]` RowVersion
- **JWT Authentication** with ASP.NET Core Identity and role-based access
- **Ocelot API Gateway** — single entry point with rate limiting
- **Angular 16** SPA frontend with auth, products, cart, checkout
- **Cloud-ready** — Dockerfile templates for AWS ECS Fargate / Azure Container Apps

---

## 🏗️ Architecture

```
Angular SPA → Ocelot Gateway (JWT + Rate Limiting)
                    │
    ┌───────────────┼───────────────┐
    ▼               ▼               ▼               ▼
 Product        Inventory        Order           Payment
 Service        Service          Service         Service
    │               │               │               │
    └───── RabbitMQ (Topic Exchange + DLQ) ─────────┘
    │               │               │               │
 SQL Server     SQL Server      SQL Server       SQL Server
                    │               │
                  Redis Cache (shared)
```

See **[ARCHITECTURE.md](ARCHITECTURE.md)** for the full Mermaid diagram.

---

## 🧩 Patterns Demonstrated

| Pattern | Description |
|---------|-------------|
| Choreography Saga | No central orchestrator — each service reacts to events |
| Dead-Letter Queue | Poison messages isolated for manual inspection/replay |
| Retry + Exponential Back-off | Transient failures recovered with jitter |
| Circuit Breaker | Failing downstream? Fast-fail instead of cascading |
| Cache-Aside | Read from Redis first → miss → query DB → store in Redis |
| Optimistic Concurrency | `RowVersion` prevents lost updates during flash sales |
| Publisher Confirms | Broker ACKs ensure at-least-once message delivery |
| Rate Limiting | Fixed-window per-IP limiter protects during traffic spikes |
| Repository Pattern | Data access abstracted behind interfaces |
| Competing Consumer | Multiple instances consume from the same queue |
| API Gateway | Single entry point for all client requests |

📖 **[FLOW_DOCUMENTATION.md](FLOW_DOCUMENTATION.md)** — Detailed explanation of every pattern with step-by-step diagrams.

---

## 🚀 Quick Start

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Docker](https://docs.docker.com/install/) (for RabbitMQ and Redis)
- [Node.js 18+](https://nodejs.org/) (for Angular frontend)

### 1. Start Infrastructure

```bash
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management
docker run -d --name redis -p 6379:6379 redis:7-alpine
```

### 2. Run the Services

Open the solution in Visual Studio, set **multiple startup projects** (all 5),
and press F5. Or from the terminal:

```bash
dotnet run --project Ecommerce.ApiGateway
dotnet run --project Ecommerce.Services.Product
dotnet run --project Ecommerce.Services.Inventory
dotnet run --project Ecommerce.Services.Order
dotnet run --project Ecommerce.Services.Payment
```

### 3. Run the Frontend

```bash
cd ecommerce-frontend
npm install
ng serve
```

Open http://localhost:4200 — the Angular app proxies API calls to the gateway at :5000.

---

## 📡 API Endpoints

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/auth/register` | — | Register new user |
| POST | `/api/auth/login` | — | Login → JWT token |
| GET | `/api/products` | — | Browse catalog |
| POST | `/api/orders` | JWT | Place order (triggers saga) |
| GET | `/api/orders` | JWT | View your orders |
| GET | `/api/inventory` | JWT | Stock levels |
| GET | `/api/payments` | JWT | Payment history |

---

## ☁️ Deployment

This project includes ready-to-use deployment guides for both cloud providers:

- **AWS ECS Fargate** — serverless containers, ALB routing, ECR, CloudWatch
- **Azure Container Apps** — serverless containers, auto-scaling, ACR, App Insights

📖 **[DEPLOYMENT.md](DEPLOYMENT.md)** — Complete step-by-step guide with Dockerfile
templates, docker-compose, task definitions, and CI/CD pipeline.

---

## 🛠️ Tech Stack

| Layer | Technology |
|-------|------------|
| Backend | .NET 8, ASP.NET Core Web API, C# 12 |
| ORM | Entity Framework Core 8.0.11 |
| Messaging | RabbitMQ 3.x (RabbitMQ.Client 6.8.1) |
| Resilience | Polly 8.6.6, Microsoft.Extensions.Http.Resilience |
| Caching | Redis (StackExchange.Redis 2.12.8) |
| Auth | JWT Bearer + ASP.NET Core Identity |
| Gateway | Ocelot 23.4.2 |
| Frontend | Angular 16 |
| Database | SQL Server (LocalDB for dev, managed for prod) |

---

## 📁 Project Structure

```
Ecommerce.Microservices/
├── Ecommerce.Shared/              # Shared library (DTOs, events, messaging, resilience)
│   ├── Auth/                      # JWT settings, token service, auth extensions
│   ├── Caching/                   # Redis cache service + DI extensions
│   ├── DTOs/                      # Shared data transfer objects
│   ├── Events/                    # Integration event classes
│   ├── Logging/                   # Structured logging extensions
│   ├── Messaging/                 # RabbitMQ publisher, consumer base, constants
│   └── Resilience/                # Polly pipeline + rate limiting config
├── Ecommerce.ApiGateway/          # Ocelot gateway (port 5000)
├── Ecommerce.Services.Product/    # Product catalog service (port 5001)
├── Ecommerce.Services.Inventory/  # Inventory management (port 5002)
├── Ecommerce.Services.Order/      # Order + Auth service (port 5003)
├── Ecommerce.Services.Payment/    # Payment processing (port 5004)
├── ecommerce-frontend/            # Angular 16 SPA
├── ARCHITECTURE.md                # Architecture diagram
├── FLOW_DOCUMENTATION.md          # Pattern explanations (detailed)
├── DEPLOYMENT.md                  # Cloud deployment guide
└── publish-to-github.ps1          # Script to publish with structured commits
```

---

## ⚠️ Disclaimer

This is a **demo/learning project** built to showcase microservices patterns and
distributed systems concepts. It is not intended for production use without
additional hardening (secret management, proper Outbox implementation, integration
tests, etc.).

---

## 📄 License

MIT — feel free to use this as a learning resource or portfolio project.
