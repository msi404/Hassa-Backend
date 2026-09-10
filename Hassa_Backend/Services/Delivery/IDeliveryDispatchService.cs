using Hassa_Backend.Models.Entities.Core;

namespace Hassa_Backend.Services.Deliveries;

public interface IDeliveryDispatchService
{
    bool RequiresDispatch(Order order);
    decimal GetDeliveryFee(Order order);
    Task<Delivery> DispatchAsync(Order order, CancellationToken cancellationToken = default);
}
