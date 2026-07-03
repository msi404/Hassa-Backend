namespace Hassa_Backend.Models.Entities;

public class CardsRegion : BaseEntity
{
    public string Name { get; set; }
    public string NameEn { get; set; }
    public string ImagePath { get; set; }
    public ICollection<Product> Products { get; set; }
}