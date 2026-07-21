namespace Hassa_Backend.Models.Entities.Core;

public class Delivery : BaseEntity
{
    public string HoldId { get; set; } = string.Empty;
    public DateTime HoldCreatedAt { get; set; }
    public string DeliveryError { get; set; } = string.Empty;
}
