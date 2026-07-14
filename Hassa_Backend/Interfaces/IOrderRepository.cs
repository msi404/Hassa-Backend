using Hassa_Backend.Models.Entities.Core;

namespace Hassa_Backend.Interfaces;

public interface IOrderRepository : IRepositoryBase<Order>
{
    public Task<IEnumerable<Order>> GetAllOrders(bool trackChanges);
    public Task<Order?> GetOrderById(Guid orderId, bool trackChanges);

}