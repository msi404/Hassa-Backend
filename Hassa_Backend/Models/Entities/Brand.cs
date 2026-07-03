namespace Hassa_Backend.Models.Entities;

public class Brand : BaseEntity
{
    public string Title { get; set; }
    public string TitleEn { get; set; }
    public string ImagePath { get; set; }
    public ICollection<Product> Products { get; set; }
}