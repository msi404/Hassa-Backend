using Hassa_Backend.Models.Enums;
using Type = Hassa_Backend.Models.Enums.Type;

namespace Hassa_Backend.Models.Entities;

public class Product : BaseEntity
{
    public string Title { get; set; }
    public string TitleEn { get; set; }
    public string Description { get; set; }
    public string DescriptionEn { get; set; }
    public string Instructions { get; set; }
    public string InstructionsEn { get; set; }
    public int ApiProductId { get; set; }
    public bool IsPublished { get; set; }
    public bool OutOfStock { get; set; }
    public int OrderIndex { get; set; }
    public ProductSource Source { get; set; }
    public Type Type { get; set; }
    public ProductType ProductType { get; set; }

    public Guid PricingId { get; set; }
    public Pricing? Pricing { get; set; }

    public decimal CartLimit { get; set; } 
    public string ImagePath { get; set; }
    public string ImageList { get; set; }

    public Guid BrandId { get; set; }
    public Brand? Brand { get; set; }

    public Guid PlatformId { get; set; }
    public Platform? Platform { get; set; }
    public Guid CardsRegionId { get; set; }
    public CardsRegion? CardsRegion { get; set; }
}