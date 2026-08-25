using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface ICartService
{
    Task<OrderDTO?> GetCartAsync(CancellationToken cancellationToken = default);
    Task<OrderDTO> AddItemAsync(AddCartItemDTO dto, CancellationToken cancellationToken = default);
    Task<OrderDTO> AddOfferAsync(Guid offerId, CancellationToken cancellationToken = default);
    Task<OrderDTO?> UpdateItemAsync(Guid orderItemId, int quantity, CancellationToken cancellationToken = default);
    Task<OrderDTO?> RemoveItemAsync(Guid orderItemId, CancellationToken cancellationToken = default);
    Task<OrderDTO?> ClearAsync(CancellationToken cancellationToken = default);
}
