using Ecommerce.Services.Product.Models;
using Ecommerce.Services.Product.Repositories;
using Ecommerce.Shared.Caching;
using Ecommerce.Shared.DTOs;

namespace Ecommerce.Services.Product.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _repository;
    private readonly ICacheService _cache;
    private readonly ILogger<ProductService> _logger;

    private const string AllProductsCacheKey = "products:all";
    private static string ProductCacheKey(Guid id) => $"products:{id}";

    public ProductService(IProductRepository repository, ICacheService cache, ILogger<ProductService> logger)
    {
        _repository = repository;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IEnumerable<ProductDto>> GetAllAsync(CancellationToken ct = default)
    {
        var cached = await _cache.GetAsync<List<ProductDto>>(AllProductsCacheKey, ct);
        if (cached is not null) return cached;

        var products = await _repository.GetAllAsync(ct);
        var dtos = products.Select(MapToDto).ToList();
        await _cache.SetAsync(AllProductsCacheKey, dtos, TimeSpan.FromMinutes(5), ct);
        return dtos;
    }

    public async Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var cached = await _cache.GetAsync<ProductDto>(ProductCacheKey(id), ct);
        if (cached is not null) return cached;

        var product = await _repository.GetByIdAsync(id, ct);
        if (product is null) return null;

        var dto = MapToDto(product);
        await _cache.SetAsync(ProductCacheKey(id), dto, TimeSpan.FromMinutes(10), ct);
        return dto;
    }

    public async Task<ProductDto> CreateAsync(CreateProductDto dto, CancellationToken ct = default)
    {
        var entity = new ProductEntity
        {
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            StockQuantity = dto.StockQuantity
        };

        var created = await _repository.AddAsync(entity, ct);
        _logger.LogInformation("Product created: {ProductId} - {ProductName}", created.Id, created.Name);

        await InvalidateProductCacheAsync(ct);
        return MapToDto(created);
    }

    public async Task<ProductDto?> UpdateAsync(Guid id, UpdateProductDto dto, CancellationToken ct = default)
    {
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity is null) return null;

        entity.Name = dto.Name;
        entity.Description = dto.Description;
        entity.Price = dto.Price;

        await _repository.UpdateAsync(entity, ct);
        _logger.LogInformation("Product updated: {ProductId}", id);

        await InvalidateProductCacheAsync(ct);
        await _cache.RemoveAsync(ProductCacheKey(id), ct);
        return MapToDto(entity);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity is null) return false;

        await _repository.DeleteAsync(id, ct);
        _logger.LogInformation("Product soft-deleted: {ProductId}", id);

        await InvalidateProductCacheAsync(ct);
        await _cache.RemoveAsync(ProductCacheKey(id), ct);
        return true;
    }

    public async Task<bool> CheckStockAsync(Guid id, int quantity, CancellationToken ct = default)
    {
        var entity = await _repository.GetByIdAsync(id, ct);
        return entity is not null && entity.StockQuantity >= quantity;
    }

    private async Task InvalidateProductCacheAsync(CancellationToken ct)
    {
        await _cache.RemoveAsync(AllProductsCacheKey, ct);
    }

    private static ProductDto MapToDto(ProductEntity e) =>
        new(e.Id, e.Name, e.Description, e.Price, e.StockQuantity);
}
