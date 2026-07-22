using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class OrderItemDTO : BaseDTO
    {
        public Guid OrderId { get; set; }
        public string ServiceCode { get; set; } = string.Empty;
        public ItemType ItemType { get; set; }
        public string ExternalItemId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public string Currency { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalPrice { get; set; }
    }
}
