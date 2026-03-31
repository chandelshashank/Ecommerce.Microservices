using System.Linq.Expressions;
using Ecommerce.Services.Product.Models;

namespace Ecommerce.Services.Product.Repositories;

public interface IProductRepository
{
    Task<IEnumerable<ProductEntity>> GetAllAsync(CancellationToken ct = default);
    Task<ProductEntity?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IEnumerable<ProductEntity>> FindAsync(Expression<Func<ProductEntity, bool>> predicate, CancellationToken ct = default);
    Task<ProductEntity> AddAsync(ProductEntity entity, CancellationToken ct = default);
    Task UpdateAsync(ProductEntity entity, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
