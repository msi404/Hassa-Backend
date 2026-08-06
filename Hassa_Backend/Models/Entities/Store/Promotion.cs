using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Store;

public class Promotion : BaseEntity
{
    public string PromoCode { get; set; } = string.Empty;
    public DiscountType DiscountType { get; set; }
    public decimal DiscountAmount { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public bool Active { get; set; } = true;
    public int TotalUsagePerUser { get; set; }
    public int TotalUsage { get; set; }

    public PromotionContext Context { get; set; } = default!;
    public ICollection<Core.Order> Orders { get; set; } = new List<Core.Order>();
}
