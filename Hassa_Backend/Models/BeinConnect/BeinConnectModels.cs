using System.ComponentModel.DataAnnotations;
using Hassa_Backend.Models.Enums;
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

public sealed class BeinSubscriptionUpdateRequest
{
    [Required, StringLength(100)]
    [JsonPropertyName("first_name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [JsonPropertyName("last_name")]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    [JsonPropertyName("province_id")]
    public int ProvinceId { get; set; }

    [RegularExpression(@"^\d{6}$")]
    [JsonPropertyName("otp_code")]
    public string? OtpCode { get; set; }

    [StringLength(4096)]
    [JsonPropertyName("verification_token")]
    public string? VerificationToken { get; set; }

    [EnumDataType(typeof(OtpDeliveryChannel))]
    [JsonPropertyName("otp_channel")]
    public OtpDeliveryChannel OtpChannel { get; set; } = OtpDeliveryChannel.SMS;
}

public sealed class BeinOtpVerificationRequest
{
    [Required]
    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [Required, RegularExpression(@"^[0-9]{6}$")]
    [JsonPropertyName("otp_code")]
    public string OtpCode { get; set; } = string.Empty;
}

public sealed class BeinOtpVerificationResult
{
    public bool Verified { get; init; }
    public string VerificationToken { get; init; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; init; }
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
