namespace Hassa_Backend.Models.Entities.Store;

public class CardsRegion : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public ICollection<Product> Products { get; set; } = new List<Product>();
}