using System.Text.Json;
using Hassa_Backend.Models.BeinConnect;

namespace Hassa_Backend.Services.BeinConnect;

public interface IBeinConnectClient
{
    Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
        CancellationToken cancellationToken = default);

    Task<JsonElement> CreateSubscriptionAsync(
        string planId,
        string clientName,
        string firstName,
        string lastName,
        string phone,
        int provinceId,
        CancellationToken cancellationToken = default);
}
