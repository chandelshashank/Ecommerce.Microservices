# 📚 Ecommerce Microservices — Pattern & Flow Documentation

> **Purpose:** This document explains every design pattern, architectural decision, and
> message flow used in this project. Written for developers who are learning
> distributed systems, microservices, and event-driven architecture.

---

## Table of Contents

1. [High-Level Architecture](#1-high-level-architecture)
2. [Order Saga Flow (Step by Step)](#2-order-saga-flow-step-by-step)
3. [Patterns Catalogue](#3-patterns-catalogue)
   - 3.1 [Repository Pattern](#31-repository-pattern)
   - 3.2 [Cache-Aside Pattern](#32-cache-aside-pattern)
   - 3.3 [Choreography Saga Pattern](#33-choreography-saga-pattern)
   - 3.4 [Dead-Letter Queue (DLQ)](#34-dead-letter-queue-dlq)
   - 3.5 [Retry with Exponential Back-off + Jitter](#35-retry-with-exponential-back-off--jitter)
   - 3.6 [Circuit Breaker Pattern](#36-circuit-breaker-pattern)
   - 3.7 [Rate Limiting](#37-rate-limiting)
   - 3.8 [Optimistic Concurrency Control (OCC)](#38-optimistic-concurrency-control-occ)
   - 3.9 [Publisher Confirms](#39-publisher-confirms)
   - 3.10 [Outbox Pattern (referenced)](#310-outbox-pattern-referenced)
   - 3.11 [Competing Consumer Pattern](#311-competing-consumer-pattern)
   - 3.12 [API Gateway Pattern](#312-api-gateway-pattern)
4. [Message Queue Failure Recovery](#4-message-queue-failure-recovery)
5. [EF Core Concurrency Handling](#5-ef-core-concurrency-handling)
6. [Logging & Observability](#6-logging--observability)
7. [Authentication & Authorization](#7-authentication--authorization)

---

## 1. High-Level Architecture

```
                   ┌─────────────────┐
                   │  Angular 16 SPA │
                   └────────┬────────┘
                            │ HTTP (JWT Bearer)
                   ┌────────▼────────┐
                   │  Ocelot Gateway  │  :5000
                   │  (Rate Limiting) │
                   └───┬───┬───┬───┬─┘
          ┌────────────┘   │   │   └────────────┐
          ▼                ▼   ▼                ▼
   ┌──────────┐    ┌───────────┐    ┌───────────┐    ┌───────────┐
   │ Product  │    │ Inventory │    │   Order   │    │  Payment  │
   │ Service  │    │  Service  │    │  Service  │    │  Service  │
   │  :5001   │    │   :5002   │    │   :5003   │    │   :5004   │
   └────┬─────┘    └────┬──────┘    └────┬──────┘    └────┬──────┘
        │               │               │               │
        │  EF Core      │  EF Core      │  EF Core +    │  EF Core
        │  SQL Server   │  SQL Server   │  Identity     │  SQL Server
        │               │               │  SQL Server   │
        └───────────────┴───────┬───────┴───────────────┘
                                │
                     ┌──────────▼──────────┐
                     │     RabbitMQ        │
                     │  (Topic Exchange)   │
                     │  + Dead Letter Qs   │
                     └──────────┬──────────┘
                                │
                     ┌──────────▼──────────┐
                     │   Redis (Cache)     │
                     └─────────────────────┘
```

---

## 2. Order Saga Flow (Step by Step)

This is the **complete lifecycle** of placing an order. Each numbered step shows
which service does what, the RabbitMQ event published, and the consumer that
picks it up.

```
User clicks "Place Order"
        │
        ▼
┌───────────────────────────────────────────────────────────────────────┐
│ STEP 1: Order Service — PlaceOrderAsync()                            │
│  • Validates request (product exists via HTTP call to Product Svc)   │
│  • If Product Service is DOWN → falls back to Redis cached product   │
│  • Creates OrderEntity with Status = "Pending"                       │
│  • Saves to SQL Server                                               │
│  • Publishes "OrderPlacedEvent" to RabbitMQ                          │
│    Exchange: ecommerce.exchange                                      │
│    Routing Key: order.placed                                         │
└───────────────────────────┬───────────────────────────────────────────┘
                            │
                            ▼
┌───────────────────────────────────────────────────────────────────────┐
│ STEP 2: Inventory Service — OrderPlacedConsumer.HandleAsync()        │
│  • Receives OrderPlacedEvent from queue "inventory.reservation.queue"│
│  • Calls InventoryService.ReserveStockAsync()                        │
│  • Checks: is (Quantity - ReservedQuantity) >= requested?            │
│  • YES → increments ReservedQuantity, saves with RowVersion check    │
│       → publishes InventoryReservedEvent { IsReserved = true }       │
│  • NO  → publishes InventoryReservedEvent { IsReserved = false }     │
│                                                                       │
│  If DbUpdateConcurrencyException (two users ordered same product     │
│  at same time) → retries up to 3 times with fresh data               │
└───────────────────────────┬───────────────────────────────────────────┘
                            │
                            ▼
┌───────────────────────────────────────────────────────────────────────┐
│ STEP 3: Payment Service — InventoryReservedConsumer.HandleAsync()    │
│  • Receives InventoryReservedEvent from "payment.process.queue"      │
│  • If IsReserved == false → publishes PaymentCompletedEvent with     │
│    IsSuccess = false (saga compensation path)                         │
│  • If IsReserved == true:                                            │
│    → Creates PaymentEntity, processes payment (simulated)             │
│    → Publishes PaymentCompletedEvent { IsSuccess = true/false }      │
└───────────────────────────┬───────────────────────────────────────────┘
                            │
                            ▼
┌───────────────────────────────────────────────────────────────────────┐
│ STEP 4: Order Service — PaymentCompletedConsumer.HandleAsync()       │
│  • Receives PaymentCompletedEvent from "order.completion.queue"      │
│  • If IsSuccess == true:                                             │
│    → Updates order Status to "Completed" ✅                          │
│  • If IsSuccess == false:                                            │
│    → Updates order Status to "Failed"                                │
│    → Publishes OrderFailedEvent to trigger compensation              │
└───────────────────────────┬───────────────────────────────────────────┘
                            │
                            ▼ (only on failure)
┌───────────────────────────────────────────────────────────────────────┐
│ STEP 5: Inventory Service — OrderFailedConsumer.HandleAsync()        │
│  (COMPENSATION / ROLLBACK)                                           │
│  • Receives OrderFailedEvent from "inventory.release.queue"          │
│  • Calls InventoryService.ReleaseStockAsync()                        │
│  • Decrements ReservedQuantity → stock is available again            │
│  • Logs the inventory transaction as "Release"                       │
└───────────────────────────────────────────────────────────────────────┘
```

### Why this order matters

| Step | Service   | What can go wrong           | Recovery mechanism                     |
|------|-----------|-----------------------------|----------------------------------------|
| 1    | Order     | Product Service down         | HTTP fallback → Redis cached product   |
| 1    | Order     | RabbitMQ down                | Publisher retry (3×) + Outbox pattern  |
| 2    | Inventory | Concurrent stock reservation | Optimistic concurrency retry (3×)      |
| 2    | Inventory | Consumer crash mid-process   | Message re-delivered (unacked)         |
| 3    | Payment   | Payment gateway timeout      | Consumer retry via x-retry-count header|
| 3    | Payment   | Max retries exceeded         | Message → DLQ for manual inspection    |
| 4    | Order     | DB save fails                | Consumer retry + DLQ                   |
| 5    | Inventory | Already released             | Operation is idempotent                |

---

## 3. Patterns Catalogue

### 3.1 Repository Pattern

**What:** Abstracts data access behind interfaces (`IProductRepository`, `IInventoryRepository`).

**Why:**
- Controllers and services don't know about EF Core or SQL — they call `repository.GetByIdAsync()`.
- Makes unit testing easy — you can mock the repository.
- If you switch from SQL Server to PostgreSQL, only the repository implementation changes.

**Files:** `Ecommerce.Services.*/Repositories/`

```
Controller → Service → IRepository ← Repository (EF Core)
                                          ↓
                                       DbContext
                                          ↓
                                      SQL Server
```

---

### 3.2 Cache-Aside Pattern

**What:** Before querying the database, check Redis. If the data is there (cache hit),
return it. If not (cache miss), query DB, store in Redis, then return.

**Why:**
- Reduces database load (especially for frequently read data like product catalogue).
- Sub-millisecond reads from Redis vs 5-50ms from SQL Server.
- Redis TTL (2 minutes) ensures data eventually refreshes.

**Files:** `Ecommerce.Shared/Caching/RedisCacheService.cs`, `ProductService.cs`, `InventoryService.cs`

```
Request → Check Redis ─── HIT ──→ Return cached data
              │
             MISS
              │
              ▼
         Query SQL Server
              │
              ▼
         Store in Redis (TTL = 2 min)
              │
              ▼
         Return fresh data
```

**Cache invalidation:** When stock changes (reserve/release/restock), we explicitly
delete the cache key so the next read gets fresh data.

---

### 3.3 Choreography Saga Pattern

**What:** A distributed transaction pattern where each service publishes an event after
completing its local transaction. The next service in the chain listens for that event.
There is **no central orchestrator** — each service knows its own responsibility.

**Why microservices can't use normal transactions:**
In a monolith, you'd wrap everything in one database transaction:
```sql
BEGIN TRANSACTION
  INSERT INTO Orders ...
  UPDATE Inventory SET Reserved = Reserved + 5
  INSERT INTO Payments ...
COMMIT
```
In microservices, each service has its own database. You can't do a single
transaction across 3 databases on 3 machines. The Saga pattern solves this.

**Our saga chain:**
```
Order Service → (OrderPlacedEvent) → Inventory Service
    → (InventoryReservedEvent) → Payment Service
        → (PaymentCompletedEvent) → Order Service
            → (if failed: OrderFailedEvent) → Inventory Service (compensate)
```

**Compensation:** If Payment fails, Order Service publishes `OrderFailedEvent`,
and Inventory Service releases the reserved stock (rollback).

---

### 3.4 Dead-Letter Queue (DLQ)

**What:** When a message fails processing after all retry attempts, it's routed to a
special "dead letter" queue instead of being lost.

**Why:**
- Prevents poison messages from blocking the queue forever.
- Operations team can inspect DLQ messages and decide: fix the bug and replay, or discard.

**How it works in RabbitMQ:**
```
Main Queue ─── consumer fails 3 times ──→ NACK (no requeue)
                                                │
                                    RabbitMQ routes to DLQ
                                                │
                                                ▼
                                      Dead Letter Queue
                                    (inspect / replay later)
```

**Configuration (in `RabbitMqConsumerBase.cs`):**
```csharp
var args = new Dictionary<string, object>
{
    { "x-dead-letter-exchange", dlqExchange },
    { "x-dead-letter-routing-key", routingKey }
};
channel.QueueDeclare(queue, durable: true, arguments: args);
```

---

### 3.5 Retry with Exponential Back-off + Jitter

**What:** When an operation fails, retry it — but wait longer between each attempt,
and add a random "jitter" so all clients don't retry at the exact same time.

**Why:**
- **Exponential back-off:** 200ms → 400ms → 800ms gives the downstream service
  time to recover instead of hammering it immediately.
- **Jitter:** If 100 clients all retry at 200ms, that's a thundering herd.
  Adding ±50ms randomness spreads the retries out.

**Used in two places:**

1. **HTTP calls (Polly Standard Resilience Handler):**
   ```
   Attempt 1: immediate
   Attempt 2: ~200ms wait
   Attempt 3: ~400ms wait
   Attempt 4: ~800ms wait (last try)
   ```

2. **RabbitMQ publisher (Polly Retry Pipeline):**
   ```
   Attempt 1: immediate
   Attempt 2: ~500ms wait
   Attempt 3: ~1000ms wait
   Attempt 4: ~2000ms wait (last try)
   → If all fail: throw MessagePublishFailedException
   ```

3. **RabbitMQ consumer (manual re-publish with header):**
   ```
   Attempt 1: immediate
   Attempt 2: ~2s wait (RetryBaseDelay × 2^0)
   Attempt 3: ~4s wait (RetryBaseDelay × 2^1)
   Attempt 4: ~8s wait (RetryBaseDelay × 2^2)
   → If all fail: NACK → message goes to DLQ
   ```

---

### 3.6 Circuit Breaker Pattern

**What:** Monitors the health of a downstream service. If too many requests fail,
the circuit "opens" and all requests fail immediately (fast-fail) without wasting
resources. After a cool-down period, a single test request is allowed through.

**States:**
```
                     success rate OK
    ┌─────────────────────────────────────┐
    ▼                                     │
 CLOSED ──── >50% failures ───→ OPEN ── wait 20s ──→ HALF-OPEN
 (normal)    (in 30s window)   (fast-     │            (test 1
              with ≥8 calls     fail)     │             request)
                                          │               │
                                          │          test succeeds
                                          │               │
                                          │               ▼
                                          └────── back to CLOSED
                                    test fails → back to OPEN
```

**Why:**
- Prevents cascade failure: if Inventory Service is down, don't let Order
  Service keep sending requests that will all timeout.
- Gives the failing service breathing room to recover.
- Fast-fail is better UX than waiting 15 seconds for a timeout.

**Configuration (`HttpClientResilienceExtensions.cs`):**
```csharp
options.CircuitBreaker.FailureRatio = 0.5;         // >50% failures
options.CircuitBreaker.MinimumThroughput = 8;       // need 8 calls minimum
options.CircuitBreaker.SamplingDuration = 30s;      // rolling 30s window
options.CircuitBreaker.BreakDuration = 20s;         // stay open for 20s
```

---

### 3.7 Rate Limiting

**What:** Limits how many requests a client (identified by IP address) can make
in a time window.

**Why:**
- Protects the system during traffic spikes (flash sales, bot attacks).
- Ensures fair access — one aggressive client can't consume all resources.
- Returns HTTP 429 (Too Many Requests) when the limit is exceeded.

**Two levels:**
| Level            | Limit          | Scope       | Purpose                     |
|------------------|----------------|-------------|-----------------------------|
| Global           | 100 req/min/IP | All APIs    | General spike protection    |
| "OrderPlacement" | 20 req/min/IP  | Place Order | Prevent order flooding      |

**How fixed-window works:**
```
Minute 0:00 ──────────────── Minute 1:00
  [request 1] [request 2] ... [request 100] [request 101 → HTTP 429!]
                                              Window resets ─────────→
```

---

### 3.8 Optimistic Concurrency Control (OCC)

**What:** Instead of locking a database row while a transaction is in progress,
EF Core adds a `RowVersion` column. When you save, EF includes the original
RowVersion in the `WHERE` clause. If another transaction changed it first,
the UPDATE affects 0 rows and EF throws `DbUpdateConcurrencyException`.

**Why:**
- **Pessimistic locking** (SELECT FOR UPDATE) blocks other readers/writers.
  In a high-traffic system, this causes deadlocks and slow throughput.
- **Optimistic locking** allows parallel reads. Conflicts are rare and
  handled by retrying with fresh data.

**Example — two users order the last 5 items simultaneously:**
```
User A reads: InventoryItem { Quantity=100, Reserved=95, RowVersion=0x01 }
User B reads: InventoryItem { Quantity=100, Reserved=95, RowVersion=0x01 }

User A saves: UPDATE SET Reserved=100 WHERE Id=X AND RowVersion=0x01
  → Success! RowVersion becomes 0x02

User B saves: UPDATE SET Reserved=100 WHERE Id=X AND RowVersion=0x01
  → 0 rows affected (RowVersion is now 0x02)!
  → EF throws DbUpdateConcurrencyException
  → InventoryService catches it, reloads, retries
  → User B reloads: Reserved=100 → (100-100) = 0 available → returns false
```

**Files:** All entity models have `[Timestamp] public byte[] RowVersion`,
`InventoryService.ReserveStockAsync()` has the retry loop.

---

### 3.9 Publisher Confirms

**What:** After publishing a message, the publisher waits for the broker to
acknowledge that it has received and persisted the message.

**Why:**
- Without confirms, `BasicPublish` is fire-and-forget — if the broker
  crashes between receiving and persisting, the message is lost.
- `WaitForConfirmsOrDie(5s)` ensures at-least-once delivery to the broker.

**Flow:**
```
Publisher → BasicPublish() → Broker receives message
                              → Broker persists to disk
                              → Broker sends ACK back
         ← WaitForConfirmsOrDie() returns successfully
```

**File:** `RabbitMqPublisher.cs` — `_channel.ConfirmSelect()` enables the mode,
`_channel.WaitForConfirmsOrDie(TimeSpan.FromSeconds(5))` waits for the ACK.

---

### 3.10 Outbox Pattern (Referenced)

**What:** When a service needs to both save to its database AND publish a message,
it writes the message to an "Outbox" table in the **same database transaction**.
A background worker then reads unsent messages and publishes them to RabbitMQ.

**Why:** Without the Outbox, you can get into an inconsistent state:
- DB save succeeds, but RabbitMQ is down → message never published.
- RabbitMQ publish succeeds, but DB save fails → message sent but no data.

**Status in this project:** The `MessagePublishFailedException` in `RabbitMqPublisher.cs`
is designed so that calling code can catch it and save to an Outbox table.
A full Outbox implementation is noted as a production enhancement.

---

### 3.11 Competing Consumer Pattern

**What:** Multiple instances of the same consumer can listen on the same queue.
RabbitMQ distributes messages round-robin across all consumers.

**Why:**
- Horizontal scaling: run 3 instances of Inventory Service and RabbitMQ
  automatically load-balances messages between them.
- If one consumer crashes, the unacknowledged messages are re-delivered
  to another consumer.

**QoS prefetch = 10:** Each consumer grabs 10 unacknowledged messages at a time.
This prevents one fast consumer from hogging all messages while others are idle.

**File:** `RabbitMqConsumerBase.cs` — `_channel.BasicQos(0, 10, false);`

---

### 3.12 API Gateway Pattern

**What:** A single entry point (Ocelot on port 5000) that routes requests to
the correct downstream microservice.

**Why:**
- The client (Angular app) talks to ONE URL, not four different ports.
- Gateway handles cross-cutting concerns: JWT authentication, CORS, rate limiting.
- If you move services to different servers/containers, only the gateway
  config changes — the client URL stays the same.

**Routing example:**
```
Client → GET /api/products       → Gateway → :5001/api/products
Client → POST /api/orders        → Gateway → :5003/api/orders
Client → POST /api/auth/login    → Gateway → :5003/api/auth/login (no auth required)
```

**File:** `Ecommerce.ApiGateway/ocelot.json`

---

## 4. Message Queue Failure Recovery

This section explains what happens when RabbitMQ is unavailable or a message
fails at various stages.

### 4.1 Publisher-side failures

| Failure                       | Recovery                                            |
|-------------------------------|-----------------------------------------------------|
| Broker temporarily down       | Polly retries 3× with exponential back-off          |
| All retries fail              | `MessagePublishFailedException` thrown               |
| Caller catches the exception  | Can persist message to Outbox table for later replay |
| Broker NACKs the message      | `WaitForConfirmsOrDie` throws → caught by retry     |

### 4.2 Connection-level failures

| Failure                       | Recovery                                            |
|-------------------------------|-----------------------------------------------------|
| TCP connection drops          | `AutomaticRecoveryEnabled = true` reconnects         |
| Network partition             | `NetworkRecoveryInterval = 10s` retries connection   |
| Exchanges/queues lost         | `TopologyRecoveryEnabled = true` re-declares them    |
| Heartbeat timeout             | `RequestedHeartbeat = 30s` detects dead peers        |

### 4.3 Consumer-side failures

| Failure                       | Recovery                                            |
|-------------------------------|-----------------------------------------------------|
| Handler throws exception      | Message re-published with `x-retry-count + 1`       |
| Max retries exceeded          | `BasicNack(requeue: false)` → DLQ                   |
| Consumer process crashes      | Unacked messages re-delivered by RabbitMQ            |
| Deserialization fails         | `BasicNack(requeue: false)` → DLQ immediately       |

### 4.4 Infrastructure events logged

All recovery events are logged with structured logging that can be monitored:
```
RabbitMQ connection SHUTDOWN: {Reason}
RabbitMQ connection RECOVERED successfully
RabbitMQ connection recovery FAILED
RabbitMQ publish retry #1 — next attempt in 500ms
CRITICAL: Failed to publish OrderPlacedEvent after all retries
```

---

## 5. EF Core Concurrency Handling

### How it works

1. Every entity has `[Timestamp] public byte[] RowVersion`.
2. EF Core generates: `UPDATE ... SET ... WHERE Id=@id AND RowVersion=@original`.
3. If another transaction modified the row, `RowVersion` won't match → 0 rows updated.
4. EF Core throws `DbUpdateConcurrencyException`.

### Where it's handled

| Service     | Method                   | Strategy                                  |
|-------------|--------------------------|-------------------------------------------|
| Inventory   | `ReserveStockAsync`      | Retry loop (3×) with reload on conflict   |
| Inventory   | `ReleaseStockAsync`      | Single retry with reload (idempotent)     |
| Product     | CRUD operations          | RowVersion checked automatically by EF    |
| Order       | Status updates           | RowVersion checked automatically by EF    |
| Payment     | Status transitions       | RowVersion checked automatically by EF    |

### Why this matters for e-commerce

During a flash sale, 1000 users might try to reserve the last 50 units of a product
simultaneously. Without concurrency control, overselling would occur. With `RowVersion`:
- Most reservations succeed on the first attempt.
- A few conflicts are retried and succeed on the second attempt.
- Once stock hits zero, subsequent reservations correctly return "insufficient stock".

---

## 6. Logging & Observability

### Structured Logging

All logs use `ILogger<T>` with structured message templates:
```csharp
_logger.LogWarning("Resilience retry #{Attempt} for {Client} after {Delay}ms",
    args.AttemptNumber, clientName, args.RetryDelay.TotalMilliseconds);
```

The `{Attempt}`, `{Client}`, `{Delay}` placeholders become searchable fields
in Azure Monitor (Application Insights) or AWS CloudWatch.

### Cloud Monitoring Setup

See [DEPLOYMENT.md](DEPLOYMENT.md) for full configuration, but in summary:

- **Azure:** Add `Microsoft.ApplicationInsights.AspNetCore` NuGet → structured logs
  flow to Application Insights → query with KQL in Log Analytics.
- **AWS:** Logs written to stdout → ECS Fargate captures them → CloudWatch Logs
  → query with CloudWatch Insights.

### Key log events to alert on

| Log Level | Event                              | Action                     |
|-----------|------------------------------------|-----------------------------|
| Critical  | Failed to publish after all retries| Check RabbitMQ health       |
| Error     | Circuit OPENED for {Client}        | Check downstream service    |
| Error     | Concurrency retries exhausted      | Check for hot-spot contention|
| Warning   | Message sent to DLQ                | Inspect and replay          |
| Warning   | Connection SHUTDOWN                | Check network/broker        |

---

## 7. Authentication & Authorization

### Flow

```
1. User registers → POST /api/auth/register → Identity creates user + role
2. User logs in   → POST /api/auth/login    → Server returns JWT token
3. User calls API → Authorization: Bearer <token> in header
4. Gateway validates JWT → forwards to downstream service
5. Downstream service also validates JWT (defense in depth)
```

### JWT Token Structure

```
Header:  { alg: "HS256", typ: "JWT" }
Payload: { sub: "user-id", email: "user@email.com", role: "Customer", exp: ... }
Signature: HMAC-SHA256(header + payload, secret-key)
```

### Role-based Access

| Role     | Can Access                                          |
|----------|-----------------------------------------------------|
| Customer | Browse products, place orders, view own orders       |
| Admin    | All of above + manage products, view all orders      |

---

## Quick Reference — File → Pattern Mapping

| File                                     | Pattern(s) Used                           |
|------------------------------------------|-------------------------------------------|
| `Shared/Messaging/RabbitMqPublisher.cs`  | Retry, Publisher Confirms, Outbox (ref)   |
| `Shared/Messaging/RabbitMqConsumerBase.cs`| DLQ, Competing Consumer, Retry            |
| `Shared/Messaging/RabbitMqServiceExtensions.cs` | Connection Recovery              |
| `Shared/Resilience/HttpClientResilienceExtensions.cs` | Retry, Circuit Breaker, Rate Limiting, Timeout |
| `Shared/Caching/RedisCacheService.cs`    | Cache-Aside                               |
| `Services.Inventory/Services/InventoryService.cs` | Repository, Cache-Aside, OCC, Saga |
| `Services.Order/Services/OrderService.cs`| Repository, Cache Fallback, Saga          |
| `Services.*/Repositories/*`             | Repository Pattern                         |
| `ApiGateway/ocelot.json`                | API Gateway Pattern                        |
| `Services.*/Models/*Entity.cs`          | Optimistic Concurrency (RowVersion)        |

---

*Document version: 1.0 — Generated for learning purposes alongside the demo codebase.*
