using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql.Replication.PgOutput.Messages;

namespace Hassa_Backend.Models.Entities.Store;

public class Product : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string InstructionsEn { get; set; } = string.Empty;
    public int ApiProductId { get; set; }
    public bool IsPublished { get; set; } = false;
    public bool OutOfStock { get; set; } = false;
    public int OrderIndex { get; set; }
    public ProductSource Source { get; set; }
    public bool IsKey { get; set; }
    public ProductType ProductType { get; set; }
    public string? PremiumPlanId { get; set; }

    public string Currency { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }

    public decimal CartLimit { get; set; }


    public string ImagePath { get; set; } = string.Empty;
    public string? ImageList { get; set; }

    public Guid BrandId { get; set; }
    public Brand Brand { get; set; } = default!;

    public Guid PlatformId { get; set; }
    public Platform Platform { get; set; } = default!;

    // CardsRegion is disabled for now (not removed) - keep this optional so products no longer
    // depend on it.
    public Guid? CardsRegionId { get; set; }
    public CardsRegion? CardsRegion { get; set; }


    public decimal? CardActualPrice { get; set; }
    public string? CardCurrency { get; set; }
}
