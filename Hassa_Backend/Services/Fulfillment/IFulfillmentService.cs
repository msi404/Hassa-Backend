using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Fulfillment;

public interface IFulfillmentService
{
    Task<FulfillmentResponse> ConfirmAndFulfillAsync(Guid paymentId, CancellationToken cancellationToken = default);

    /// Masked card list for an order's owner - no redeemable codes. Throws InvalidOperationException
    /// if the order doesn't exist or doesn't belong to the current user (same message either way,
    /// so callers can't use this to probe for other users' order ids).
    Task<IReadOnlyList<IssuedCardSummaryDTO>> GetCardsForOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    /// Decrypts and returns one card's redeemable code on demand. The code is never persisted in
    /// plaintext - only the provider's encrypted serial is stored, so this re-decrypts every call.
    Task<IssuedCardDTO> RevealCardAsync(Guid orderId, Guid cardIssuanceId, CancellationToken cancellationToken = default);
}
