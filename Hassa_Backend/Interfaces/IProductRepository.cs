using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Interfaces;

public interface IProductRepository : IRepositoryBase<Product>
{
    public Task<IEnumerable<Product>> GetAllProducts(bool trackChanges);
}