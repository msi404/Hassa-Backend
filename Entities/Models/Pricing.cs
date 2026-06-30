namespace Hassa_Backend.Entities.Models;

public class Pricing : BaseEntity
{
    public decimal TotalPrice { get; set; }
    public decimal SubTotal { get; set; }
    public decimal ShippingCost { get; set; }
    public decimal DiscountAmount { get; set; }
}