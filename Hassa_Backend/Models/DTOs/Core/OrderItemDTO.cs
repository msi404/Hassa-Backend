namespace Hassa_Backend.Models.DTOs.Core
{
    public class OrderItemDTO : BaseDTO
    {
        public Guid OrderId { get; set; }
        public Guid ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ProductImagePath { get; set; }
        public int Quantity { get; set; }
        public string Currency { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal OfferDiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalPrice { get; set; }
    }
}
