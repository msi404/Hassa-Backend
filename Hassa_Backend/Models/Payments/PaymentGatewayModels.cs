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

    /// Ask the gateway to tokenize the card used for this payment (QiCard: needPaymentToken/tokenType;
    /// Tabadul: send clientId so EPG can associate any binding it creates - see TabadulGateway).
    public bool SavePaymentMethod { get; set; }

    /// The current user's id, sent to Tabadul as clientId when known so bindings can be associated
    /// with them. Null gateways that don't use it (QiCard, ZainCash) simply ignore this.
    public Guid? UserId { get; set; }
}

/// A standalone "save a card, no charge" request - no order/amount involved.
public sealed class TokenizationRequest
{
    public Guid UserId { get; set; }
    public string ReturnUrl { get; set; } = string.Empty;
}

/// Charges a previously saved token/binding directly instead of starting a fresh redirect flow.
public sealed class ChargeTokenRequest
{
    public Guid OrderId { get; set; }
    public string OrderReference { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IQD";
    public string Token { get; set; } = string.Empty;
    public bool AppChannel { get; set; }
    public Guid? UserId { get; set; }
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

    /// The provider token (QiCard) or binding id (Tabadul) captured for this payment, when one was
    /// requested/available. Null unless the payment/tokenization succeeded and the gateway reported one.
    public string? Token { get; set; }
    public string? TokenType { get; set; }
    public DateTime? TokenExpiresAt { get; set; }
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

    /// Charge a previously saved payment method directly instead of starting a fresh redirect.
    /// When set, the saved method's own provider is used and Provider above is ignored.
    public Guid? PaymentMethodId { get; set; }

    /// Ask the gateway to tokenize the card used for this payment, so it can be saved afterwards.
    public bool SavePaymentMethod { get; set; }
}

public sealed class TokenizeRequestDto
{
    public PaymentProvider Provider { get; set; }
    public string ReturnUrl { get; set; } = string.Empty;
}

public sealed class TokenizationInitiationResponse
{
    public Guid TokenizationId { get; set; }
    public string ProviderReference { get; set; } = string.Empty;
    public string RedirectUrl { get; set; } = string.Empty;
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? Error { get; set; }
    public int? ProviderStatusCode { get; set; }
    public string? ProviderErrorCode { get; set; }
}
