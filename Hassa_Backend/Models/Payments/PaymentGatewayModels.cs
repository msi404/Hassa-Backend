using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Payments;

public sealed class InitiatePaymentRequest
{
    public Guid OrderId { get; set; }
    public string OrderReference { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IQD";
    public string ReturnUrl { get; set; } = string.Empty;
}

public sealed class InitiatePaymentResult
{
    public string ProviderReference { get; set; } = string.Empty;
    public string RedirectUrl { get; set; } = string.Empty;
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string RawResponse { get; set; } = string.Empty;

    /// Why the provider refused to start the payment. Null on success.
    public string? Error { get; set; }
}

public sealed class PaymentVerificationResult
{
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string ProviderReference { get; set; } = string.Empty;
    public string RawResponse { get; set; } = string.Empty;
    public string? Error { get; set; }
}

public sealed class PaymentCallbackData
{
    public IDictionary<string, string> Query { get; set; } = new Dictionary<string, string>();
    public string RawBody { get; set; } = string.Empty;
    public IDictionary<string, string> Headers { get; set; } = new Dictionary<string, string>();
}

public sealed class PaymentInitiationResponse
{
    public Guid PaymentId { get; set; }
    public string ProviderReference { get; set; } = string.Empty;
    public string RedirectUrl { get; set; } = string.Empty;
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    /// Why the provider refused to start the payment. Null on success.
    public string? Error { get; set; }
}

public sealed class InitiatePaymentDto
{
    public Guid OrderId { get; set; }
    public PaymentProvider Provider { get; set; }
}
