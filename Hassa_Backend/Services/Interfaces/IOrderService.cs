using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Helpers;

namespace Hassa_Backend.Services.Interfaces;

public interface IOrderService
    : IServiceBase<OrderDTO, OrderCreateDTO, OrderUpdateDTO, OrderFilterDTO>
{
    /// Same shape as GetById, but scoped to the given user - returns null if the order doesn't
    /// exist or belongs to someone else, so callers can't distinguish the two cases.
    Task<OrderDTO?> GetForUserAsync(Guid userId, Guid orderId, CancellationToken cancellationToken = default);

    /// Returns an unshaped page scoped to the specified user so the controller can attach safe
    /// card-issuance summaries before applying the optional fields projection.
    Task<PagedList<OrderDTO>> GetAllForUserAsync(
        Guid userId,
        OrderFilterDTO filter,
        CancellationToken cancellationToken = default);
}
