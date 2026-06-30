namespace Hassa_Backend.Entities.Models;

public class Delivery : BaseEntity
{
    public string HoldId { get; set; }
    public DateTime HoldCreatedAt { get; set; }
    public string DeliveryError { get; set; }
}