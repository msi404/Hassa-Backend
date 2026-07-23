using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class OrderDTO : BaseDTO
    {
        public string OrderNumber { get; set; } = string.Empty;
        public Guid UserId { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
        public string Currency { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string? ExternalReference { get; set; }
        public ICollection<OrderItemDTO> OrderItems { get; set; } = new List<OrderItemDTO>();

        public Guid? PaymentId { get; set; }
        public Guid? PromotionId { get; set; }
        public Guid? DeliveryId { get; set; }
    }

    public class OrderCreateDTO
    {
        public Guid UserId { get; set; }
        public string Currency { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
        public string? Comments { get; set; }
        public Guid? PromotionId { get; set; }
        public List<OrderItemCreateDTO> Items { get; set; } = new();
    }

    public class OrderItemCreateDTO
    {
        public string ServiceCode { get; set; } = string.Empty;
        public ItemType ItemType { get; set; }
        public string ExternalItemId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public string HoldId { get; set; } = string.Empty;
    }

    public class OrderUpdateDTO
    {
        public OrderStatus Status { get; set; }
        public PaymentStatus PaymentStatus { get; set; }
        public string? ExternalReference { get; set; }
    }

    public class OrderFilterDTO : BaseFilter
    {
        public string? OrderNumber { get; set; }
        public Guid? UserId { get; set; }
        public OrderStatus? Status { get; set; }
        public PaymentStatus? PaymentStatus { get; set; }
        public string? Currency { get; set; }
    }
}
