namespace Hassa_Backend.Models.Entities.Store;

public class PlatformType : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public int OrderIndex { get; set; }

    // Platform types group root platforms. PlatformService enforces that child
    // platforms cannot be assigned directly to a type.
    public ICollection<Platform> Platforms { get; set; } = new List<Platform>();
}
