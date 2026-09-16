using Hassa_Backend.Models.DTOs;

namespace Hassa_Backend.Models.DTOs.Core;

public class BeinConnectSubscriptionDTO : BaseDTO
{
    public Guid OrderItemId { get; set; }
    public string OrderItemName { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public int ProvinceId { get; set; }
    public bool IsClaimed { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}

public sealed class BeinSubscriptionUpdateResult : BeinConnectSubscriptionDTO
{
    // True only when this PUT sent an OTP and activation is waiting for verification.
    public bool RequiresOtp { get; set; }
}
