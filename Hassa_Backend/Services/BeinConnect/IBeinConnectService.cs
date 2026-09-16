using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.BeinConnect;

public interface IBeinConnectService
{
    Task<IReadOnlyList<BeinConnectSubscriptionDTO>> GetUnclaimedSubscriptionsAsync(
        CancellationToken cancellationToken = default);

    Task<BeinOtpVerificationResult> VerifySubscriptionOtpAsync(
        Guid orderItemId,
        BeinOtpVerificationRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
        CancellationToken cancellationToken = default);

    Task<BeinSubscriptionUpdateResult> UpdateSubscriptionAsync(
        Guid orderItemId,
        BeinSubscriptionUpdateRequest request,
        CancellationToken cancellationToken = default);
}
