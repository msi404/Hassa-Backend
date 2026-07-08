using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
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

        public Guid PricingId { get; set; }
        public PricingSimplifiedDTO Pricing { get; set; } = default!;

        public decimal CartLimit { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }
        public BrandSimplifiedDTO Brand { get; set; } = default!;

        public Guid PlatformId { get; set; }
        public PlatformSimplifiedDTO Platform { get; set; } = default!;
        public Guid CardsRegionId { get; set; }
        public CardsRegionSimplifiedDTO CardsRegion { get; set; } = default!;
    }

    public class ProductCreateDTO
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

        public Guid PricingId { get; set; }

        public decimal CartLimit { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }

        public Guid PlatformId { get; set; }
        public Guid CardsRegionId { get; set; }
    }

    public class ProductUpdateDTO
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

        public Guid PricingId { get; set; }

        public decimal CartLimit { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }

        public Guid PlatformId { get; set; }
        public Guid CardsRegionId { get; set; }
    }

    public class ProductFilterDTO : BaseFilter
    {
        public string? Title { get; set; } 
        public string? TitleEn { get; set; } 
        public Guid? BrandId { get; set; }
        public Guid? PricingId { get; set; }

        public Guid? PlatformId { get; set; }
        public Guid? CardsRegionId { get; set; }
        public ProductSource? Source { get; set; }
        public bool? IsKey { get; set; }
        public ProductType? ProductType { get; set; }
        public bool? OutOfStock { get; set; }
    }
}
