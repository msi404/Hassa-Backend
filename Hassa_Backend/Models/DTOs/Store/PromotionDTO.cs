using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Store
{
    public class PromotionDTO : BaseDTO
    {
        public string PromoCode { get; set; } = string.Empty;
        public DiscountType DiscountType { get; set; }
        public decimal DiscountAmount { get; set; }
        public DateTime StartAt { get; set; } = DateTime.UtcNow;
        public DateTime EndAt { get; set; } = DateTime.UtcNow.AddYears(1);
        public bool Active { get; set; } = true;
        public int TotalUsagePerUser { get; set; }
        public int TotalUsage { get; set; }
        public PromotionContextDTO Context { get; set; } = new();
    }

    public class PromotionCreateDTO
    {
        public string PromoCode { get; set; } = string.Empty;
        public DiscountType DiscountType { get; set; }
        public decimal DiscountAmount { get; set; }
        public DateTime StartAt { get; set; } = DateTime.UtcNow;
        public DateTime EndAt { get; set; } = DateTime.UtcNow.AddYears(1);
        public bool Active { get; set; } = true;
        public int TotalUsagePerUser { get; set; }
        public int TotalUsage { get; set; }

        /// <summary>Omit or send null to apply the promotion to every product, platform, and user.</summary>
        public PromotionContextWriteDTO? Context { get; set; }
    }

    public class PromotionUpdateDTO
    {
        public string PromoCode { get; set; } = string.Empty;
        public DiscountType DiscountType { get; set; }
        public decimal DiscountAmount { get; set; }
        public DateTime StartAt { get; set; } = DateTime.UtcNow;
        public DateTime EndAt { get; set; } = DateTime.UtcNow.AddYears(1);
        public bool Active { get; set; } = true;
        public int TotalUsagePerUser { get; set; }
        public int TotalUsage { get; set; }

        /// <summary>Omit or send null to apply the promotion to every product, platform, and user.</summary>
        public PromotionContextWriteDTO? Context { get; set; }
    }

    public class PromotionFilterDTO : BaseFilter
    {
        public string? PromoCode { get; set; } 
        public DiscountType? DiscountType { get; set; }
        public decimal? DiscountAmount { get; set; }
        public bool? Active { get; set; }
        public DateTime? AvailableAt { get; set; }
    }

    public class PromotionContextDTO : BaseDTO
    {
        public Guid PromotionId { get; set; }
        public PromotionContextType Context { get; set; }
        public Guid[] ContextIds { get; set; } = [];
        public string[] PhoneNumbers { get; set; } = [];
    }

    public class PromotionContextFilterDTO : BaseFilter
    {
        public Guid? PromotionId { get; set; }
        public PromotionContextType? Context { get; set; }
        public Guid? ContextId { get; set; }
        public string? PhoneNumber { get; set; }
    }

    public class PromotionContextWriteDTO
    {
        public PromotionContextType Context { get; set; }
        public Guid[] ContextIds { get; set; } = [];
        public string[] PhoneNumbers { get; set; } = [];
    }
}
