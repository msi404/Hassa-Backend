using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Store
{
    public class ProductDTO : BaseDTO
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

        public string Currency { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }

        public decimal CartLimit { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }
        public BrandSimplifiedDTO Brand { get; set; } = default!;

        public Guid PlatformId { get; set; }
        public PlatformSimplifiedDTO Platform { get; set; } = default!;

        // CardsRegion is disabled for now (not removed).
        public Guid? CardsRegionId { get; set; }
        public CardsRegionSimplifiedDTO? CardsRegion { get; set; }
    }

    public class ProductSimplifiedDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public bool OutOfStock { get; set; }
        public string Currency { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
    }

    public class ProductCreateDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public int ApiProductId { get; set; }
        public bool IsPublished { get; set; } = false;
        public int OrderIndex { get; set; }
        public ProductSource Source { get; set; }
        public bool IsKey { get; set; }
        public ProductType ProductType { get; set; }

        public string Currency { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }

        public decimal CartLimit { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }
        public Guid PlatformId { get; set; }
        // CardsRegion is disabled for now (not removed).
        public Guid? CardsRegionId { get; set; }
    }

    public class ProductUpdateDTO
    {
        public string? Title { get; set; }
        public string? TitleEn { get; set; }
        public bool IsPublished { get; set; } = false;
        public int OrderIndex { get; set; }
        public bool IsKey { get; set; }
        public ProductType ProductType { get; set; }

        public string Currency { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }

        public decimal CartLimit { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }
        public Guid PlatformId { get; set; }
        // CardsRegion is disabled for now (not removed).
        public Guid? CardsRegionId { get; set; }
    }

    public class ProductFilterDTO : BaseFilter
    {
        public string? Title { get; set; }
        public string? TitleEn { get; set; }
        public Guid? BrandId { get; set; }

        public Guid? PlatformId { get; set; }
        public Guid? CardsRegionId { get; set; }
        public ProductSource? Source { get; set; }
        public bool? IsKey { get; set; }
        public ProductType? ProductType { get; set; }
        public bool? OutOfStock { get; set; }
    }
}
