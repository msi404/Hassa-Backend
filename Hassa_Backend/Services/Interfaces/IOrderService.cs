using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface IOrderService
    : IServiceBase<OrderDTO, OrderCreateDTO, OrderUpdateDTO, OrderFilterDTO>
{
    /// Same shape as GetById, but scoped to the given user - returns null if the order doesn't
    /// exist or belongs to someone else, so callers can't distinguish the two cases.
    Task<OrderDTO?> GetForUserAsync(Guid userId, Guid orderId, CancellationToken cancellationToken = default);
}
