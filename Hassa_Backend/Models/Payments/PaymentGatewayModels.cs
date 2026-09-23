using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Payments;

public sealed class InitiatePaymentRequest
{
    /// Unique ID for this payment attempt. Unlike OrderId, this changes when the customer retries
    /// payment for the same order and can therefore be used as a provider idempotency reference.
    public Guid PaymentAttemptId { get; set; } = Guid.NewGuid();

    public Guid OrderId { get; set; }
    public string OrderReference { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IQD";
    public string ReturnUrl { get; set; } = string.Empty;

    /// True when the customer is paying from the mobile app (QiCard mobile SDK) rather than a browser.
    public bool AppChannel { get; set; }

    /// User known to the merchant. Gateways that support customer-bound saved methods use this
    /// as their client identifier; gateways that do not need it ignore it.
    public Guid? UserId { get; set; }

    /// Generate and persist a reusable payment method after this payment succeeds.
    public bool SavePaymentMethod { get; set; }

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
    public const string PaymentExpiredErrorCode = "PAYMENT_EXPIRED";

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string ProviderReference { get; set; } = string.Empty;
    public string RawResponse { get; set; } = string.Empty;
    public string? Error { get; set; }

    /// Application-defined failure code; does not contain raw provider error details.
    public string? ErrorCode { get; set; }

    /// Card metadata for the saved-payment-method list, when the gateway's response includes it.
    /// Best effort - null when the gateway doesn't report it (or on a non-card payment).
    public string? CardLastFour { get; set; }
    public string? CardBrand { get; set; }

    /// The provider token (QiCard) or binding id (Tabadul) captured for this payment, when one was
    /// requested/available. Null unless the payment/tokenization succeeded and the gateway reported one.
    public string? Token { get; set; }
    public string? TokenType { get; set; }
    public DateTime? TokenExpiresAt { get; set; }

    /// Our local Payment.Id, when a gateway's signed callback identifies the payment directly
    /// (ZainCash merchantReferenceId). Internal routing only - not part of the API response.
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid? PaymentAttemptId { get; set; }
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

    /// Pending UserPaymentMethods row created for a pay-and-save checkout. The frontend can use
    /// this ID with /api/UserPaymentMethods/{id}/status and /verify after payment completes.
    public Guid? TokenizationId { get; set; }

    public PaymentProvider Provider { get; set; }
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

    /// Generate and persist a reusable method while paying with a new card.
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
    public UserPaymentMethodStatus Status { get; set; } = UserPaymentMethodStatus.Pending;
    public string? Error { get; set; }
    public int? ProviderStatusCode { get; set; }
    public string? ProviderErrorCode { get; set; }
}
