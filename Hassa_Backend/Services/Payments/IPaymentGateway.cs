using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;

namespace Hassa_Backend.Services.Payments;

public interface IPaymentGateway
{
    PaymentProvider Provider { get; }
    Task<InitiatePaymentResult> InitiateAsync(InitiatePaymentRequest request, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> VerifyAsync(string providerReference, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> HandleCallbackAsync(PaymentCallbackData data, CancellationToken cancellationToken = default);
}
