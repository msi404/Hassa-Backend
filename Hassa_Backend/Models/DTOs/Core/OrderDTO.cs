using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class OrderDTO : BaseDTO
    {
        public string OrderNumber { get; set; } = string.Empty;
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public Source Source { get; set; }
        public string Comments { get; set; } = string.Empty;
        public Guid PaymentId { get; set; }
        public PaymentDTO Payment { get; set; }
        public Guid PricingId { get; set; }
        public PricingDTO Pricing { get; set; } = default!;
        public Guid PromotionId { get; set; }
        public PromotionDTO Promotion { get; set; } = default!;
        public Guid DeliveryId { get; set; }
        public Delivery Delivery { get; set; } = default!;
        public ICollection<OrderItemDTO> OrderItems { get; set; } = new List<OrderItemDTO>();
    }

}
