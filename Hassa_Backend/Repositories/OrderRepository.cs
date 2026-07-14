using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Microsoft.EntityFrameworkCore;
using Hassa_Backend.Models.Entities.Core;

namespace Hassa_Backend.Repositories;

public class OrderRepository(AppData repositoryContext) : RepositoryBase<Order>(repositoryContext), IOrderRepository
{
    public async Task<IEnumerable<Order>> GetAllOrders(bool trackChanges)
    {
        var order = await FindAll(trackChanges)
            .OrderBy(o => o.Comments)
            .ToListAsync();
        return order;
    }

    public async Task<Order?> GetOrderById(Guid orderId, bool trackChanges)
    {
        var order = await FindByCondition(order => order.Id.Equals(orderId), trackChanges).SingleOrDefaultAsync();
        if (order is not null) return order;
        return null;
    }
}