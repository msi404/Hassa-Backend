using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Payments;

public sealed class InitiatePaymentRequest
{
    public Guid OrderId { get; set; }
    public string OrderReference { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IQD";
    public string ReturnUrl { get; set; } = string.Empty;

    /// True when the customer is paying from the mobile app (QiCard mobile SDK) rather than a browser.
    public bool AppChannel { get; set; }
}

public sealed class InitiatePaymentResult
{
    public string ProviderReference { get; set; } = string.Empty;
    public string RedirectUrl { get; set; } = string.Empty;
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string RawResponse { get; set; } = string.Empty;

    /// Why the provider refused to start the payment. Null on success.
    public string? Error { get; set; }

    /// The HTTP status returned by the provider. Null when the request never reached it.
    public int? ProviderStatusCode { get; set; }

    /// The provider's application-level error code, when its response contains one.
    public string? ProviderErrorCode { get; set; }
}

public sealed class PaymentVerificationResult
{
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string ProviderReference { get; set; } = string.Empty;
    public string RawResponse { get; set; } = string.Empty;
    public string? Error { get; set; }

    /// Card metadata for the saved-payment-method list, when the gateway's response includes it.
    /// Best effort - null when the gateway doesn't report it (or on a non-card payment).
    public string? CardLastFour { get; set; }
    public string? CardBrand { get; set; }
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
    public int? ProviderStatusCode { get; set; }
    public string? ProviderErrorCode { get; set; }
}

public sealed class PaymentInitiationException : InvalidOperationException
{
    public PaymentInitiationException(
        PaymentProvider provider,
        string message,
        int? providerStatusCode,
        string? providerErrorCode)
        : base(message)
    {
        Provider = provider;
        ProviderStatusCode = providerStatusCode;
        ProviderErrorCode = providerErrorCode;
    }

    public PaymentProvider Provider { get; }
    public int? ProviderStatusCode { get; }
    public string? ProviderErrorCode { get; }
    public bool ReachedProvider => ProviderStatusCode.HasValue;
}

public sealed class InitiatePaymentDto
{
    public Guid OrderId { get; set; }
    public PaymentProvider Provider { get; set; }

    /// True when initiating from the mobile app (QiCard mobile SDK) rather than a browser.
    public bool AppChannel { get; set; }
}
