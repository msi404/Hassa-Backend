namespace Hassa_Backend.Models.DTOs.Store
{
    public class PricingDTO :BaseDTO
    {
        public decimal TotalPrice { get; set; }
        public decimal SubTotal { get; set; }
        public decimal ShippingCost { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal InstallmentPrice { get; set; }

    }
    public  class PricingSimplifiedDTO
    {
        public decimal TotalPrice { get; set; }
        public decimal SubTotal { get; set; }
        public decimal ShippingCost { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal InstallmentPrice { get; set; }
    }

    public class PricingCreateDTO
    {
        public decimal TotalPrice { get; set; }
        public decimal SubTotal { get; set; }
        public decimal ShippingCost { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal InstallmentPrice { get; set; }
    }

    public class PricingUpdateDTO
    {
        public decimal TotalPrice { get; set; }
        public decimal SubTotal { get; set; }
        public decimal ShippingCost { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal InstallmentPrice { get; set; }
    }

    public class PricingFilterDTO : BaseFilter
    {
        public decimal? TotalPrice { get; set; }
        public decimal? SubTotal { get; set; }
        public decimal? ShippingCost { get; set; }
        public decimal? DiscountAmount { get; set; }
    }
}
