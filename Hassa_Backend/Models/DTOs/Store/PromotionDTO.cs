using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Store
{
    public class PromotionDTO : BaseDTO
    {
        public string PromoCode { get; set; } = string.Empty;
        public DiscountType DiscountType { get; set; }
        public decimal DiscountAmount { get; set; }
    }

    public class PromotionCreateDTO
    {
        public string PromoCode { get; set; } = string.Empty;
        public DiscountType DiscountType { get; set; }
        public decimal DiscountAmount { get; set; }
    }

    public class PromotionUpdateDTO
    {
        public string PromoCode { get; set; } = string.Empty;
        public DiscountType DiscountType { get; set; }
        public decimal DiscountAmount { get; set; }
    }

    public class PromotionFilterDTO : BaseFilter
    {
        public string? PromoCode { get; set; } 
        public DiscountType? DiscountType { get; set; }
        public decimal? DiscountAmount { get; set; }
    }
}
