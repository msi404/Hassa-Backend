namespace Hassa_Backend.Models.Entities;

public class Province : BaseEntity
{
    public string Name { get; set; }
    public ICollection<Region> Regions { get; set; }
}