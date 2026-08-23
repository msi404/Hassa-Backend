using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Payments.QiCard;

public sealed class QiCardCreatePaymentRequest
{
    [JsonPropertyName("requestId")]
    public string RequestId { get; set; } = string.Empty;

    [JsonPropertyName("amount")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Amount { get; set; }

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = "IQD";

    [JsonPropertyName("finishPaymentUrl")]
    public string FinishPaymentUrl { get; set; } = string.Empty;

    [JsonPropertyName("notificationUrl")]
    public string NotificationUrl { get; set; } = string.Empty;

    [JsonPropertyName("appChannel")]
    public bool AppChannel { get; set; }

    /// Request a payment token be generated for this payment (saved-while-paying flow).
    [JsonPropertyName("needPaymentToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NeedPaymentToken { get; set; }

    /// Kind of token requested: AUTH / NON_RECUR / UNAUTH. See QiCardOptions.DefaultTokenType.
    [JsonPropertyName("tokenType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TokenType { get; set; }

    /// True for the standalone "save a card, don't charge anything" flow - omits amount entirely.
    [JsonPropertyName("nonPaymentOperation")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NonPaymentOperation { get; set; }
}

/// Pay-with-token request. Distinct shape from QiCardCreatePaymentRequest - the doc nests the token
/// under paymentData rather than sending it flat.
public sealed class QiCardChargeTokenRequest
{
    [JsonPropertyName("requestId")]
    public string RequestId { get; set; } = string.Empty;

    /// Saved methods in checkout are selected by the customer and are not subscription charges.
    /// Sending true requires a token with recurring capability and makes QiCard reject UNAUTH and
    /// NON_RECUR tokens with error 35 (INVALID_TOKEN_TYPE).
    [JsonPropertyName("recurrent")]
    public bool Recurrent { get; set; }

    /// The customer authenticated the card while creating the NON_RECUR token. This backend
    /// charge has no browser/card data with which to start another 3DS challenge.
    [JsonPropertyName("withoutAuthenticate")]
    public bool WithoutAuthenticate { get; set; }

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = "IQD";

    [JsonPropertyName("paymentData")]
    public QiCardTokenPaymentData PaymentData { get; set; } = new();

    [JsonPropertyName("finishPaymentUrl")]
    public string FinishPaymentUrl { get; set; } = string.Empty;

    [JsonPropertyName("notificationUrl")]
    public string NotificationUrl { get; set; } = string.Empty;
}

public sealed class QiCardTokenPaymentData
{
    [JsonPropertyName("paymentType")]
    public string PaymentType { get; set; } = "PAYMENT_TOKEN";

    [JsonPropertyName("paymentToken")]
    public string PaymentToken { get; set; } = string.Empty;
}

public sealed class QiCardPaymentResponse
{
    [JsonPropertyName("requestId")]
    public string? RequestId { get; set; }

    [JsonPropertyName("paymentId")]
    public string? PaymentId { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("canceled")]
    public bool Canceled { get; set; }

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("currency")]
    public string? Currency { get; set; }

    [JsonPropertyName("formUrl")]
    public string? FormUrl { get; set; }

    [JsonPropertyName("tokenGenerationRequested")]
    public bool TokenGenerationRequested { get; set; }

    [JsonPropertyName("details")]
    public QiCardPaymentDetails? Details { get; set; }

    /// Present once the underlying payment reaches SUCCESS, when a token was requested.
    [JsonPropertyName("paymentToken")]
    public QiCardPaymentToken? PaymentToken { get; set; }
}

public sealed class QiCardPaymentDetails
{
    [JsonPropertyName("resultCode")]
    public string? ResultCode { get; set; }

    [JsonPropertyName("resultDescription")]
    public string? ResultDescription { get; set; }
}

public sealed class QiCardPaymentToken
{
    [JsonPropertyName("token")]
    public string? Token { get; set; }

    [JsonPropertyName("originalPaymentId")]
    public string? OriginalPaymentId { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("validTo")]
    public DateTime? ValidTo { get; set; }
}

public sealed class QiCardWebhookPayload
{
    [JsonPropertyName("paymentId")]
    public string? PaymentId { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}
