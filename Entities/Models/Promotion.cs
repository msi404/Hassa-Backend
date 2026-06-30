using Hassa_Backend.Enums;

namespace Hassa_Backend.Entities.Models;

public class Promotion : BaseEntity
{
    public string PromoCode { get; set; }
    public DiscountType DiscountType { get; set; }
    public decimal DiscountAmount { get; set; }
}