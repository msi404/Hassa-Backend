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
public sealed class TabadulOrderStatusResponse
{
    /// EPG order state: 0 registered but not paid, 1 approved (one-phase) or held
    /// (two-phase), 2 deposited, 3 reversed, 4 refunded, 6 declined.
    public int? OrderStatus { get; set; }

    public string? OrderNumber { get; set; }
    public long? Amount { get; set; }

    [JsonConverter(typeof(NumberOrStringConverter))]
    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }
}
