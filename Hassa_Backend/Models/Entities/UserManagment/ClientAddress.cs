namespace Hassa_Backend.Models.Entities.UserManagment;

public class ClientAddress : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = default!;
    public string SeconderyPhone { get; set; } = string.Empty;
    public string AdressText { get; set; } = string.Empty;
    public string AddressPoint { get; set; } = string.Empty;
    public TimeOnly ReceiveTime { get; set; }
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public Guid RegionId { get; set; }
    public Region Region { get; set; } = default!;

    public string? Notes { get; set; }
}