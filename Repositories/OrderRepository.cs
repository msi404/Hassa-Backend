using Hassa_Backend.Data;
using Hassa_Backend.Entities.Models;
using Hassa_Backend.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Repositories;

public class OrderRepository(RepositoryContext repositoryContext) : RepositoryBase<Order>(repositoryContext), IOrderRepository
{
    public async Task<IEnumerable<Order>> GetAllOrders(bool trackChanges)
    {
        var order = await FindAll(trackChanges)
            .OrderBy(o => o.Comments)
            .ToListAsync();
        return order;
    }
}