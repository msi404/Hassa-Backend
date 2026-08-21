using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Boxy;

public sealed class BoxyCreateOrderRequest
{
    [JsonPropertyName("is_fragile")]
    public bool IsFragile { get; set; }

    [JsonPropertyName("ready_to_pick_up")]
    public bool ReadyToPickUp { get; set; }

    [JsonPropertyName("shipment_fee_type")]
    public string ShipmentFeeType { get; set; } = "BY_MERCHANT";

    [JsonPropertyName("payment_type")]
    public string PaymentType { get; set; } = "PREPAID";

    [JsonPropertyName("pick_up_type")]
    public string PickUpType { get; set; } = "PICK_UP";

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("products")]
    public List<BoxyOrderProduct> Products { get; set; } = [];

    [JsonPropertyName("contact")]
    public BoxyOrderContact Contact { get; set; } = new();

    [JsonPropertyName("size")]
    public string Size { get; set; } = "M";

    [JsonPropertyName("custom_id")]
    public string? CustomId { get; set; }

    [JsonPropertyName("saved_pick_up_address_uid")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SavedPickUpAddressUid { get; set; }
}

public sealed class BoxyOrderProduct
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("price")]
    public long Price { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }
}

public sealed class BoxyOrderContact
{
    [JsonPropertyName("full_name")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("address_text")]
    public string AddressText { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("secondary_phone")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SecondaryPhone { get; set; }

    [JsonPropertyName("email")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; set; }

    [JsonPropertyName("region_name")]
    public string RegionName { get; set; } = string.Empty;

    [JsonPropertyName("province_code")]
    public string ProvinceCode { get; set; } = string.Empty;
}

public sealed class BoxyApiResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("code")]
    public JsonElement? Code { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("object")]
    public JsonElement? Object { get; set; }
}

public sealed class BoxyCreateOrderResult
{
    [JsonPropertyName("order")]
    public BoxyOrderResult Order { get; set; } = new();
}

public sealed class BoxyOrderResult
{
    [JsonPropertyName("uid")]
    public string Uid { get; set; } = string.Empty;

    [JsonPropertyName("platform_code")]
    public string PlatformCode { get; set; } = string.Empty;

    [JsonPropertyName("tracking_auth_code")]
    public string? TrackingAuthCode { get; set; }
}

public sealed class BoxyOrderSnapshot
{
    [JsonPropertyName("uid")]
    public string Uid { get; set; } = string.Empty;

    [JsonPropertyName("platform_code")]
    public string PlatformCode { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public BoxyOrderStatus Status { get; set; } = new();

    [JsonPropertyName("tracking_page")]
    public string? TrackingPage { get; set; }

    [JsonPropertyName("tracking_auth_page")]
    public string? TrackingAuthPage { get; set; }

    [JsonPropertyName("exception_comment")]
    public string? ExceptionComment { get; set; }

    [JsonPropertyName("merchant_action_required")]
    public JsonElement? MerchantActionRequired { get; set; }

    [JsonPropertyName("merchant_action_required_merchant_text")]
    public string? MerchantActionRequiredText { get; set; }

    [JsonPropertyName("updated_at")]
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class BoxyOrderStatus
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("slug")]
    public string? Slug { get; set; }

    [JsonPropertyName("merchant_title")]
    public string? MerchantTitle { get; set; }
}
