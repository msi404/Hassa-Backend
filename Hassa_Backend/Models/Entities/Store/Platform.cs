namespace Hassa_Backend.Models.Entities.Store;

//TODO : Update DTO 
public class Platform : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public ICollection<Product> Products { get; set; } = new List<Product>();

    public string? Color1 {  get; set; } = string.Empty;

    public string? Color2 { get; set; } = string.Empty;

    public Guid? PlatformParantId { get; set; }
    public Platform? PlatformParant { get; set; }

    public string? PlatformApiId { get; set; }  


    public Guid? PlatformTypeId { get; set; }
    public PlatformType? PlatformType { get; set; } 

}

// TODO : create DTO, Service, Controller for PlatformType
public class PlatformType : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;

    public ICollection<Platform> Platforms { get; set; } = new List<Platform>(); // Navigation property for related Platforms [Only parants]  DTOOOOO




}