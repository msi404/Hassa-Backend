using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Payments.Tabadul;

/// Response from register.do. EPG returns either orderId + formUrl, or an error pair.
public sealed class TabadulRegisterResponse
{
    public string? OrderId { get; set; }
    public string? FormUrl { get; set; }

    [JsonConverter(typeof(NumberOrStringConverter))]
    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }
}

/// Response from getOrderStatus.do. Note EPG uses PascalCase here (ErrorCode,
/// OrderStatus) but camelCase on register.do, hence case-insensitive binding.
public class TabadulOrderStatusResponse
{
    /// EPG order state: 0 registered but not paid, 1 approved (one-phase) or held
    /// (two-phase), 2 deposited, 3 reversed, 4 refunded, 6 declined.
    // Accept an integer or its quoted representation without accepting arbitrary status text.
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? OrderStatus { get; set; }

    public string? OrderNumber { get; set; }
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long? Amount { get; set; }

    [JsonConverter(typeof(NumberOrStringConverter))]
    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }

    public string? BindingId { get; set; }
    public TabadulBindingInfo? BindingInfo { get; set; }
    public TabadulCardAuthInfo? CardAuthInfo { get; set; }
    public string? Pan { get; set; }
}

/// The EPG-compatible extended status shape uses bindingInfo and cardAuthInfo.
/// Reference: https://www.bpcpayments.com/integration/api/rest.html (extended order status).
/// The merchant collection has no response examples; retain top-level bindingId compatibility
/// until the exact Tabadul deployment's response is confirmed.
public sealed class TabadulOrderStatusExtendedResponse : TabadulOrderStatusResponse
{
}

public sealed class TabadulBindingInfo
{
    public string? ClientId { get; set; }
    public string? BindingId { get; set; }
}

public sealed class TabadulCardAuthInfo
{
    public string? MaskedPan { get; set; }
    public string? Pan { get; set; }
    public string? PaymentSystem { get; set; }
}
