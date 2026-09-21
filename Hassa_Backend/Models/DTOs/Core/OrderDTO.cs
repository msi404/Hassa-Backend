using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.Enums;
using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;
using Hassa_Backend.Helpers;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class OrderDTO : BaseDTO
    {
        public string OrderNumber { get; set; } = string.Empty;
        public Guid UserId { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
        public PaymentProvider? PaymentProvider { get; set; }
        public string Currency { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal PromotionDiscountAmount { get; set; }
        public decimal OfferDiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal DeliveryFee { get; set; }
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

        /// <summary>
        /// Safe card summaries for the current-user order-history list. Each CardId is the
        /// CardIssuance.Id required by the reveal endpoint; redeemable serials are excluded.
        /// Other order endpoints leave this null so their existing response shape is unchanged.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<IssuedCardSummaryDTO>? Cards { get; set; }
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
        public string? ExternalReference { get; set; }
    }

    public class OrderFilterDTO : BaseFilter, IOrderSelectionFilter, IValidatableObject
    {
        public string? OrderNumber { get; set; }
        public Guid? UserId { get; set; }
        public OrderStatus? Status { get; set; }
        public PaymentStatus? PaymentStatus { get; set; }
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public OrderStatus? OrderStatus { get; set; }
        public PaymentType? PaymentType { get; set; }
        public DeliveryStatus? DeliveryStatus { get; set; }
        OrderStatus? IOrderSelectionFilter.OrderStatus => OrderStatus ?? Status;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var error in OrderSelection.ValidationErrors(this))
                yield return error;
            if (Status.HasValue && OrderStatus.HasValue && Status != OrderStatus)
                yield return new("Status and OrderStatus must agree when both are supplied.", ["Status", "OrderStatus"]);
        }
        public string? Currency { get; set; }

        /// <summary>
        /// Optional explicit ordering by creation date. When set, it overrides the generic
        /// SortBy/SortDir parameters.
        /// </summary>
        public OrderDateSort? SortByDate { get; set; }
    }
}
