using Hassa_Backend.Models.BeinConnect;

namespace Hassa_Backend.Services.BeinConnect;

public interface IBeinConnectService
{
    Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
        CancellationToken cancellationToken = default);

    Task<BeinActivationResult> ActivateAsync(
        BeinActivationRequest request,
        CancellationToken cancellationToken = default);
}
