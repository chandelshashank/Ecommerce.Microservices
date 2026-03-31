using Ecommerce.Services.Inventory.Models;
using Ecommerce.Services.Inventory.Repositories;
using Ecommerce.Shared.Caching;
using Ecommerce.Shared.DTOs;
using Ecommerce.Shared.Events;
using Ecommerce.Shared.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Inventory.Services;

// ─────────────────────────────────────────────────────────────────────────────
// PATTERNS USED:
//   1. Repository Pattern — data access is abstracted behind IInventoryRepository
//   2. Cache-Aside Pattern — read from Redis cache first, fall back to DB
//   3. Optimistic Concurrency — RowVersion prevents two simultaneous reservations
//      from overselling stock (EF throws DbUpdateConcurrencyException)
//   4. Choreography Saga — publishes InventoryReservedEvent so the Payment
//      service can continue the saga without any central orchestrator
//   5. Retry on Concurrency — if a concurrency conflict occurs, we reload
//      and retry up to 3 times before giving up
// ─────────────────────────────────────────────────────────────────────────────

public class InventoryService : IInventoryService
{
    private readonly IInventoryRepository _repository;
    private readonly IRabbitMqPublisher _publisher;
    private readonly ICacheService _cache;
    private readonly ILogger<InventoryService> _logger;

    private const string AllInventoryCacheKey = "inventory:all";
    private static string InventoryCacheKey(Guid productId) => $"inventory:product:{productId}";

    /// <summary>Max retries when a DbUpdateConcurrencyException occurs.</summary>
    private const int MaxConcurrencyRetries = 3;

    public InventoryService(
        IInventoryRepository repository,
        IRabbitMqPublisher publisher,
        ICacheService cache,
        ILogger<InventoryService> logger)
    {
        _repository = repository;
        _publisher = publisher;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IEnumerable<InventoryDto>> GetAllAsync(CancellationToken ct = default)
    {
        // Cache-Aside: check Redis first → avoids DB round-trip on every request
        var cached = await _cache.GetAsync<List<InventoryDto>>(AllInventoryCacheKey, ct);
        if (cached is not null) return cached;

        var items = await _repository.GetAllAsync(ct);
        var dtos = items.Select(i => new InventoryDto(i.Id, i.ProductId, i.Quantity - i.ReservedQuantity, i.Warehouse)).ToList();
        await _cache.SetAsync(AllInventoryCacheKey, dtos, TimeSpan.FromMinutes(2), ct);
        return dtos;
    }

    public async Task<InventoryDto?> GetByProductIdAsync(Guid productId, CancellationToken ct = default)
    {
        var cached = await _cache.GetAsync<InventoryDto>(InventoryCacheKey(productId), ct);
        if (cached is not null) return cached;

        var item = await _repository.GetByProductIdAsync(productId, ct);
        if (item is null) return null;

        var dto = new InventoryDto(item.Id, item.ProductId, item.Quantity - item.ReservedQuantity, item.Warehouse);
        await _cache.SetAsync(InventoryCacheKey(productId), dto, TimeSpan.FromMinutes(2), ct);
        return dto;
    }

    /// <summary>
    /// Reserves stock for an order. Uses optimistic concurrency with retry:
    /// if two consumers try to reserve the same product simultaneously,
    /// one will succeed and the other will catch DbUpdateConcurrencyException,
    /// reload the row, and retry.
    /// </summary>
    public async Task<bool> ReserveStockAsync(Guid productId, Guid orderId, int quantity, CancellationToken ct = default)
    {
        // ── Optimistic concurrency retry loop ──
        for (int attempt = 0; attempt < MaxConcurrencyRetries; attempt++)
        {
            try
            {
                return await TryReserveStockAsync(productId, orderId, quantity, ct);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                // Another transaction modified the same InventoryItem row between our
                // read and write. We reload fresh data and try again.
                _logger.LogWarning(ex,
                    "Concurrency conflict reserving stock for ProductId {ProductId}, attempt {Attempt}/{MaxRetries}",
                    productId, attempt + 1, MaxConcurrencyRetries);

                if (attempt == MaxConcurrencyRetries - 1)
                {
                    _logger.LogError("All concurrency retries exhausted for ProductId {ProductId}, OrderId {OrderId}",
                        productId, orderId);

                    // Publish failure so the saga can compensate
                    await _publisher.PublishAsync(
                        MessagingConstants.EcommerceExchange,
                        MessagingConstants.RoutingKeys.InventoryReserved,
                        new InventoryReservedEvent
                        {
                            OrderId = orderId,
                            ProductId = productId,
                            Quantity = quantity,
                            IsReserved = false
                        });
                    return false;
                }

                // Small delay before retry to reduce contention
                await Task.Delay(TimeSpan.FromMilliseconds(100 * (attempt + 1)), ct);
            }
        }

        return false;
    }

    /// <summary>Core stock reservation logic — extracted so the retry loop stays clean.</summary>
    private async Task<bool> TryReserveStockAsync(Guid productId, Guid orderId, int quantity, CancellationToken ct)
    {
        var item = await _repository.GetByProductIdAsync(productId, ct);
        if (item is null || (item.Quantity - item.ReservedQuantity) < quantity)
        {
            _logger.LogWarning("Insufficient stock for ProductId {ProductId}. Requested: {Qty}", productId, quantity);

            await _publisher.PublishAsync(
                MessagingConstants.EcommerceExchange,
                MessagingConstants.RoutingKeys.InventoryReserved,
                new InventoryReservedEvent
                {
                    OrderId = orderId,
                    ProductId = productId,
                    Quantity = quantity,
                    IsReserved = false
                });

            return false;
        }

        // Modify the tracked entity — EF will include RowVersion in the WHERE clause
        item.ReservedQuantity += quantity;
        await _repository.UpdateAsync(item, ct); // throws DbUpdateConcurrencyException on conflict

        await _repository.AddTransactionAsync(new InventoryTransaction
        {
            ProductId = productId,
            OrderId = orderId,
            QuantityChange = -quantity,
            TransactionType = "Reserve",
            Reason = $"Reserved for order {orderId}"
        }, ct);

        _logger.LogInformation("Stock reserved: ProductId={ProductId}, Qty={Qty}, OrderId={OrderId}", productId, quantity, orderId);

        // Invalidate cache so subsequent reads pick up the new quantities
        await InvalidateInventoryCacheAsync(productId, ct);

        // Publish success event → triggers Payment service via choreography saga
        await _publisher.PublishAsync(
            MessagingConstants.EcommerceExchange,
            MessagingConstants.RoutingKeys.InventoryReserved,
            new InventoryReservedEvent
            {
                OrderId = orderId,
                ProductId = productId,
                Quantity = quantity,
                IsReserved = true
            });

        return true;
    }

    public async Task ReleaseStockAsync(Guid productId, Guid orderId, int quantity, CancellationToken ct = default)
    {
        var item = await _repository.GetByProductIdAsync(productId, ct);
        if (item is null) return;

        item.ReservedQuantity = Math.Max(0, item.ReservedQuantity - quantity);

        try
        {
            await _repository.UpdateAsync(item, ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Concurrency conflict releasing stock for ProductId {ProductId}. Reloading.", productId);
            // Reload and retry once — release is idempotent
            item = await _repository.GetByProductIdAsync(productId, ct);
            if (item is not null)
            {
                item.ReservedQuantity = Math.Max(0, item.ReservedQuantity - quantity);
                await _repository.UpdateAsync(item, ct);
            }
        }

        await _repository.AddTransactionAsync(new InventoryTransaction
        {
            ProductId = productId,
            OrderId = orderId,
            QuantityChange = quantity,
            TransactionType = "Release",
            Reason = $"Released for failed order {orderId}"
        }, ct);

        _logger.LogInformation("Stock released: ProductId={ProductId}, Qty={Qty}, OrderId={OrderId}", productId, quantity, orderId);
        await InvalidateInventoryCacheAsync(productId, ct);
    }

    public async Task RestockAsync(Guid productId, int quantity, string reason, CancellationToken ct = default)
    {
        var item = await _repository.GetByProductIdAsync(productId, ct);
        if (item is null) return;

        item.Quantity += quantity;
        await _repository.UpdateAsync(item, ct);

        await _repository.AddTransactionAsync(new InventoryTransaction
        {
            ProductId = productId,
            QuantityChange = quantity,
            TransactionType = "Restock",
            Reason = reason
        }, ct);

        _logger.LogInformation("Restocked: ProductId={ProductId}, Qty={Qty}", productId, quantity);
        await InvalidateInventoryCacheAsync(productId, ct);
    }

    private async Task InvalidateInventoryCacheAsync(Guid productId, CancellationToken ct)
    {
        await _cache.RemoveAsync(AllInventoryCacheKey, ct);
        await _cache.RemoveAsync(InventoryCacheKey(productId), ct);
    }
}
