using System.Linq.Expressions;
using Ecommerce.Services.Product.Data;
using Ecommerce.Services.Product.Models;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Services.Product.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly ProductDbContext _context;

    public ProductRepository(ProductDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ProductEntity>> GetAllAsync(CancellationToken ct = default)
    {
        return await _context.Products.AsNoTracking().ToListAsync(ct);
    }

    public async Task<ProductEntity?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _context.Products.FindAsync(new object[] { id }, ct);
    }

    public async Task<IEnumerable<ProductEntity>> FindAsync(Expression<Func<ProductEntity, bool>> predicate, CancellationToken ct = default)
    {
        return await _context.Products.AsNoTracking().Where(predicate).ToListAsync(ct);
    }

    public async Task<ProductEntity> AddAsync(ProductEntity entity, CancellationToken ct = default)
    {
        _context.Products.Add(entity);
        await _context.SaveChangesAsync(ct);
        return entity;
    }

    public async Task UpdateAsync(ProductEntity entity, CancellationToken ct = default)
    {
        entity.UpdatedAt = DateTime.UtcNow;
        _context.Products.Update(entity);
        await _context.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _context.Products.FindAsync(new object[] { id }, ct);
        if (entity is not null)
        {
            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
        }
    }
}
