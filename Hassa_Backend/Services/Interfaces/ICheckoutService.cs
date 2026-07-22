using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface ICheckoutService
{
    Task<CheckoutResponse> CheckoutAsync(Guid userId, CheckoutRequest request, CancellationToken cancellationToken = default);
}
