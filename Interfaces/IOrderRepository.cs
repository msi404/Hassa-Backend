using Hassa_Backend.Entities.Models;

namespace Hassa_Backend.Interfaces;

public interface IOrderRepository : IRepositoryBase<Order>
{
    public Task<IEnumerable<Order>> GetAllOrders(bool trackChanges);

}