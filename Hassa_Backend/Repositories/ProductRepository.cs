using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Microsoft.EntityFrameworkCore;
using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Repositories;

public class ProductRepository(AppData repositoryContext) : RepositoryBase<Product>(repositoryContext), IProductRepository
{
    public async Task<IEnumerable<Product>> GetAllProducts(bool trackChanges)
    {
        var products = await FindAll(trackChanges)
            .OrderBy(p => p.Title)
            .ToListAsync();
        return products;
    }
}