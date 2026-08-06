using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface ICheckoutService
{
    Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default);
    Task<PromotionPreviewResponse> PreviewPromotionAsync(PromotionPreviewRequest request, CancellationToken cancellationToken = default);
}
