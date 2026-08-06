namespace Hassa_Backend.Models.Entities.UserManagment;

public class Province : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public ICollection<Region> Regions { get; set; } = new List<Region>();
}
