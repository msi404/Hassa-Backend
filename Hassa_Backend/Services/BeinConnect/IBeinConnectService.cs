using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.BeinConnect;

public interface IBeinConnectService
{
    Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
        CancellationToken cancellationToken = default);

    Task<BeinActivationResult> ActivateAsync(
        BeinActivationRequest request,
        CancellationToken cancellationToken = default);

    Task<BeinConnectSubscriptionDTO> UpdateSubscriptionAsync(
        Guid orderItemId,
        BeinSubscriptionUpdateRequest request,
        CancellationToken cancellationToken = default);
}
