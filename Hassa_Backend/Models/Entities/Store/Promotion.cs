using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Store;

public class Promotion : BaseEntity
{
    public string PromoCode { get; set; } = string.Empty;
    public DiscountType DiscountType { get; set; }
    public decimal DiscountAmount { get; set; }
}