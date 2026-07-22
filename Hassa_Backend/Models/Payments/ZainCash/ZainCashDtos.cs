using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Payments.ZainCash;

public sealed class ZainCashInitResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("err")]
    public ZainCashError? Err { get; set; }
}

public sealed class ZainCashError
{
    [JsonPropertyName("msg")]
    public string? Msg { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}
