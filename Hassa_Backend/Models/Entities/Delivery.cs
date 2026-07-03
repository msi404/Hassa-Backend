namespace Hassa_Backend.Models.Entities;

public class Delivery : BaseEntity
{
    public string HoldId { get; set; }
    public DateTime HoldCreatedAt { get; set; }
    public string DeliveryError { get; set; }
}