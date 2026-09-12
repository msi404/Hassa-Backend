using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.BeinConnect;

public sealed class BeinConnectOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

public sealed class BeinProvince
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("prefix")]
    public string Prefix { get; set; } = string.Empty;
}

public sealed class BeinActivationRequest
{
    [JsonPropertyName("order_item_id")]
    public Guid OrderItemId { get; set; }

    // Normally configured on Product.PremiumPlanId. Kept as a fallback for compatibility
    // with the existing beIN activation form.
    [JsonPropertyName("plan_id")]
    public string? PlanId { get; set; }

    [JsonPropertyName("client_name")]
    public string? ClientName { get; set; }

    [Required]
    [JsonPropertyName("first_name")]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("last_name")]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    [JsonPropertyName("province_id")]
    public int ProvinceId { get; set; }
}

public sealed class BeinSubscriptionUpdateRequest
{
    [Required]
    [JsonPropertyName("first_name")]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("last_name")]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    [JsonPropertyName("province_id")]
    public int ProvinceId { get; set; }
}

public sealed class BeinActivationResult
{
    [JsonPropertyName("already_activated")]
    public bool AlreadyActivated { get; set; }

    [JsonPropertyName("subscription")]
    public JsonElement Subscription { get; set; }
}

internal sealed class BeinCreateSubscriptionRequest
{
    [JsonPropertyName("plan_id")]
    public string PlanId { get; init; } = string.Empty;

    [JsonPropertyName("client_name")]
    public string ClientName { get; init; } = string.Empty;

    [JsonPropertyName("first_name")]
    public string FirstName { get; init; } = string.Empty;

    [JsonPropertyName("last_name")]
    public string LastName { get; init; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; init; } = string.Empty;

    [JsonPropertyName("province_id")]
    public int ProvinceId { get; init; }
}
