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
        public decimal PromotionDiscountAmount { get; set; }
        public decimal OfferDiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public string? ExternalReference { get; set; }
        public string? RecipientName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? AdditionalPhoneNumber { get; set; }
        public DeliveryTimeSlot? PreferredDeliveryTime { get; set; }
        public string? Note { get; set; }
        public Guid? DeliveryAddressId { get; set; }
        public ICollection<OrderItemDTO> OrderItems { get; set; } = new List<OrderItemDTO>();

        public Guid? PaymentId { get; set; }
        public Guid? PromotionId { get; set; }
        public Guid? OfferId { get; set; }
        public Guid? DeliveryId { get; set; }
        public DeliveryDTO? Delivery { get; set; }
    }

    public class OrderCreateDTO
    {
        public Guid UserId { get; set; }
        public string Currency { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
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
