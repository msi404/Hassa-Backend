using Hassa_Backend.Models.Enums;
using System.ComponentModel.DataAnnotations;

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
        public bool IsSubscription { get; set; } = false;
        public bool OutOfStock { get; set; } = false;
        public int OrderIndex { get; set; }
        public ProductSource Source { get; set; }
        public bool IsKey { get; set; }
        public ProductType ProductType { get; set; }

        public string Currency { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }

        // Face value printed on the card itself (e.g. a $50 PSN card), which can be in a
        // different currency than what we actually charge (Price/Currency above).
        public decimal? CardActualPrice { get; set; }
        public string? CardCurrency { get; set; }

        public decimal CartLimit { get; set; }
        public string ImagePath { get; set; } = string.Empty;
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }
        public BrandSimplifiedDTO Brand { get; set; } = default!;

        public Guid PlatformId { get; set; }
        public PlatformSimplifiedDTO Platform { get; set; } = default!;

    }

    public class ProductSimplifiedDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public bool IsSubscription { get; set; } = false;
        public bool OutOfStock { get; set; }
        public string Currency { get; set; } = string.Empty;
        public decimal Price { get; set; }
        /// <summary>Maximum quantity per cart. Values at or below zero mean unlimited.</summary>
        public decimal CartLimit { get; set; }
        public decimal? CardActualPrice { get; set; }
        public string? CardCurrency { get; set; }
    }

    public class ProductCreateDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;

        // Everything else on the product is normally sourced from the provider (see
        // ProductService.Create), but the admin can supply these up front - they're used if the
        // provider doesn't return one.
        public string? Description { get; set; }
        public string? DescriptionEn { get; set; }
        public string? Instructions { get; set; }
        public string? InstructionsEn { get; set; }

        public int ApiProductId { get; set; }
        public bool IsPublished { get; set; } = false;
        public bool IsSubscription { get; set; } = false;
        public int OrderIndex { get; set; }
        public ProductSource Source { get; set; }
        public bool IsKey { get; set; }
        public ProductType ProductType { get; set; }
        public string? PremiumPlanId { get; set; }

        public string Currency { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }

        public decimal? CardActualPrice { get; set; }
        public string? CardCurrency { get; set; }

        public decimal CartLimit { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }
        public Guid PlatformId { get; set; }
    }

    public class ProductUpdateDTO
    {
        public string? Title { get; set; }
        public string? TitleEn { get; set; }

        // Null leaves the stored text unchanged (see ProductService.Update).
        public string? Description { get; set; }
        public string? DescriptionEn { get; set; }
        public string? Instructions { get; set; }
        public string? InstructionsEn { get; set; }

        public bool IsPublished { get; set; } = false;
        public bool IsSubscription { get; set; } = false;
        public int OrderIndex { get; set; }
        public bool IsKey { get; set; }
        public ProductType ProductType { get; set; }
        public string? PremiumPlanId { get; set; }

        public string Currency { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }

        public decimal? CardActualPrice { get; set; }
        public string? CardCurrency { get; set; }

        public decimal CartLimit { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageList { get; set; }

        public Guid BrandId { get; set; }
        public Guid PlatformId { get; set; }
    }

    public sealed class ProductPatchDTO
    {
        [Required]
        public bool? IsSubscription { get; set; }
    }

    public class ProductFilterDTO : BaseFilter
    {
        public string? Title { get; set; }
        public string? TitleEn { get; set; }
        public Guid? BrandId { get; set; }

        public Guid? PlatformId { get; set; }
        public ProductSource[]? Source { get; set; }
        public bool? IsKey { get; set; }
        public ProductType[]? ProductType { get; set; }
        public bool? OutOfStock { get; set; }
        public bool? IsPublished { get; set; }
        public bool? IsSubscription { get; set; }
        
    }
}
