using Hassa_Backend.Entities.Models;

namespace Hassa_Backend.Interfaces;

public interface IProductRepository : IRepositoryBase<Product>
{
    public Task<IEnumerable<Product>> GetAllProducts(bool trackChanges);
}