using Hassa_Backend.Models.Entities.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface IOrderService
{
    public Task<IEnumerable<Order>> GetAllOrders(bool trackChanges);
    
}