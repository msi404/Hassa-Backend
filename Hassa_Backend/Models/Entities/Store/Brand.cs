namespace Hassa_Backend.Models.Entities.Store;

public class Brand : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public ICollection<Product> Products { get; set; } = new List<Product>();
}