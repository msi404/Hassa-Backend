using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities;

public class Promotion : BaseEntity
{
    public string PromoCode { get; set; }
    public DiscountType DiscountType { get; set; }
    public decimal DiscountAmount { get; set; }
}