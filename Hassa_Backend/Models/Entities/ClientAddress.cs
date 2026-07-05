namespace Hassa_Backend.Models.Entities;

public class ClientAddress : BaseEntity
{
    public User User { get; set; }
    public string SeconderyPhone { get; set; }
    public string AdressText { get; set; }
    public string AddressPoint { get; set; }
    public TimeOnly ReceiveTime { get; set; }
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public Guid RegionId { get; set; }
    public Region Region { get; set; }
}