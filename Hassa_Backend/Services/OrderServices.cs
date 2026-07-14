using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Repositories;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

internal sealed class OrderServices(RepositoryManager repositoryManger) : IOrderService
{
    public async Task<IEnumerable<Order>> GetAllOrders(bool trackChanges)
    {
        try
        {
            var orders = await repositoryManger.Order.GetAllOrders(trackChanges);
            return orders;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            throw;
        }
    }
}