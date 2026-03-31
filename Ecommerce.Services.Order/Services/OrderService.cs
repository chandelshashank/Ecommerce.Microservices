using System.Net.Http.Json;
using Ecommerce.Services.Order.Models;
using Ecommerce.Services.Order.Repositories;
using Ecommerce.Shared.Caching;
using Ecommerce.Shared.DTOs;
using Ecommerce.Shared.Events;
using Ecommerce.Shared.Messaging;

namespace Ecommerce.Services.Order.Services;

public class OrderService : IOrderService
{
    private readonly IOrderRepository _repository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IRabbitMqPublisher _publisher;
    private readonly ICacheService _cache;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        IOrderRepository repository,
        IHttpClientFactory httpClientFactory,
        IRabbitMqPublisher publisher,
        ICacheService cache,
        ILogger<OrderService> logger)
    {
        _repository = repository;
        _httpClientFactory = httpClientFactory;
        _publisher = publisher;
        _cache = cache;
        _logger = logger;
    }

    public async Task<OrderDto> PlaceOrderAsync(CreateOrderDto dto, CancellationToken ct = default)
    {
        // Attempt to get the product — with fallback to cached data when service is down
        var product = await GetProductWithFallbackAsync(dto.ProductId, ct);
        if (product is null)
            throw new InvalidOperationException($"Product {dto.ProductId} not found or service unavailable.");

        var totalAmount = product.Price * dto.Quantity;

        var order = new OrderEntity
        {
            ProductId = dto.ProductId,
            Quantity = dto.Quantity,
            TotalAmount = totalAmount,
            CustomerEmail = dto.CustomerEmail,
            Status = OrderStatuses.Pending
        };

        var created = await _repository.AddAsync(order, ct);
        _logger.LogInformation("Order placed: {OrderId}, Total: {Amount}", created.Id, totalAmount);

        // Async event → Inventory service reserves stock
        await _publisher.PublishAsync(
            MessagingConstants.EcommerceExchange,
            MessagingConstants.RoutingKeys.OrderPlaced,
            new OrderPlacedEvent
            {
                OrderId = created.Id,
                ProductId = dto.ProductId,
                Quantity = dto.Quantity,
                TotalAmount = totalAmount,
                CustomerEmail = dto.CustomerEmail
            });

        return MapToDto(created);
    }

    public async Task<OrderDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var order = await _repository.GetByIdAsync(id, ct);
        return order is null ? null : MapToDto(order);
    }

    public async Task<IEnumerable<OrderDto>> GetAllAsync(CancellationToken ct = default)
    {
        var orders = await _repository.GetAllAsync(ct);
        return orders.Select(MapToDto);
    }

    public async Task UpdateStatusAsync(Guid orderId, string status, CancellationToken ct = default)
    {
        var order = await _repository.GetByIdAsync(orderId, ct);
        if (order is null)
        {
            _logger.LogWarning("Order {OrderId} not found for status update", orderId);
            return;
        }

        order.Status = status;
        await _repository.UpdateAsync(order, ct);
        _logger.LogInformation("Order {OrderId} status updated to {Status}", orderId, status);
    }

    /// <summary>
    /// Tries the live Product Service first; if it fails (circuit open, timeout, etc.)
    /// falls back to a cached product snapshot so orders can still be placed.
    /// </summary>
    private async Task<ProductDto?> GetProductWithFallbackAsync(Guid productId, CancellationToken ct)
    {
        var cacheKey = $"product:fallback:{productId}";

        try
        {
            var productClient = _httpClientFactory.CreateClient("ProductService");
            var response = await productClient.GetAsync($"api/products/{productId}", ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Product {ProductId} not found (HTTP {StatusCode})", productId, response.StatusCode);
                return await _cache.GetAsync<ProductDto>(cacheKey, ct);
            }

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>(ct);
            if (result?.Data is null)
                return await _cache.GetAsync<ProductDto>(cacheKey, ct);

            // Cache the product for future fallback scenarios
            await _cache.SetAsync(cacheKey, result.Data, TimeSpan.FromHours(1), ct);
            return result.Data;
        }
        catch (HttpRequestException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Product service unavailable — using cached fallback for {ProductId}", productId);
            return await _cache.GetAsync<ProductDto>(cacheKey, ct);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Product service timeout — using cached fallback for {ProductId}", productId);
            return await _cache.GetAsync<ProductDto>(cacheKey, ct);
        }
    }

    private static OrderDto MapToDto(OrderEntity e) =>
        new(e.Id, e.ProductId, e.Quantity, e.TotalAmount, e.CustomerEmail, e.Status, e.CreatedAt);
}
