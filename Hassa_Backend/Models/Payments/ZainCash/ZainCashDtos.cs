using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Payments.ZainCash;

public sealed class ZainCashOAuthResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; set; }

    [JsonPropertyName("expires_in")]
    public int ExpiresIn { get; set; }
}

public sealed class ZainCashInitRequest
{
    [JsonPropertyName("language")]
    public string Language { get; set; } = "en";

    [JsonPropertyName("externalReferenceId")]
    public Guid ExternalReferenceId { get; set; }

    [JsonPropertyName("orderId")]
    public string OrderId { get; set; } = "";

    [JsonPropertyName("serviceType")]
    public string ServiceType { get; set; } = "";

    [JsonPropertyName("amount")]
    public ZainCashAmount Amount { get; set; } = new();

    [JsonPropertyName("redirectUrls")]
    public ZainCashRedirectUrls RedirectUrls { get; set; } = new();
}

public sealed class ZainCashAmount
{
    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    [JsonPropertyName("currency")]
    public string Currency { get; set; } = "IQD";
}

public sealed class ZainCashRedirectUrls
{
    [JsonPropertyName("successUrl")]
    public string SuccessUrl { get; set; } = "";

    [JsonPropertyName("failureUrl")]
    public string FailureUrl { get; set; } = "";
}

public sealed class ZainCashInitResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("transactionDetails")]
    public ZainCashTransactionDetails? TransactionDetails { get; set; }

    [JsonPropertyName("redirectUrl")]
    public string? RedirectUrl { get; set; }

    [JsonPropertyName("err")]
    public ZainCashError? Error { get; set; }
}

public sealed class ZainCashError
{
    [JsonPropertyName("msg")]
    public string? Message { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public sealed class ZainCashInquiryResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("transactionDetails")]
    public ZainCashTransactionDetails? TransactionDetails { get; set; }
}

public sealed class ZainCashTransactionDetails
{
    [JsonPropertyName("transactionId")]
    public string? TransactionId { get; set; }

    [JsonPropertyName("orderId")]
    public string? OrderId { get; set; }
}
