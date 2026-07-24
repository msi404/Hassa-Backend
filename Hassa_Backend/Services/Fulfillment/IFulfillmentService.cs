using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Fulfillment;

public interface IFulfillmentService
{
    Task<FulfillmentResponse> ConfirmAndFulfillAsync(Guid paymentId, CancellationToken cancellationToken = default);
}
