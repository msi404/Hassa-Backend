using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Payments.QiCard;

public sealed class QiCardCreatePaymentRequest
{
    [JsonPropertyName("requestId")]
    public string RequestId { get; set; } = string.Empty;

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = "IQD";

    [JsonPropertyName("finishPaymentUrl")]
    public string FinishPaymentUrl { get; set; } = string.Empty;

    [JsonPropertyName("notificationUrl")]
    public string NotificationUrl { get; set; } = string.Empty;

    [JsonPropertyName("appChannel")]
    public bool AppChannel { get; set; }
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
}

public sealed class QiCardWebhookPayload
{
    [JsonPropertyName("paymentId")]
    public string? PaymentId { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}
