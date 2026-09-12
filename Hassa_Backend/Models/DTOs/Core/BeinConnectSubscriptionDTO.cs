using Hassa_Backend.Models.DTOs;

namespace Hassa_Backend.Models.DTOs.Core;

public sealed class BeinConnectSubscriptionDTO : BaseDTO
{
    public Guid OrderItemId { get; set; }
    public Guid UserId { get; set; }
    public int ProvinceId { get; set; }
    public bool IsClaimed { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}
