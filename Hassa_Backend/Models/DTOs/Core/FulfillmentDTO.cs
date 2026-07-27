using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class ConfirmPaymentRequest
    {
        public Guid PaymentId { get; set; }
    }

    public class IssuedCardDTO
    {
        public Guid OrderItemId { get; set; }
        public int ApiProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string SerialCode { get; set; } = string.Empty;
        public string? ValidTo { get; set; }
        public CardIssuanceStatus Status { get; set; }
    }

    public class FulfillmentResponse
    {
        public OrderDTO Order { get; set; } = default!;
        public PaymentStatus PaymentStatus { get; set; }
        public bool Fulfilled { get; set; }
        public string? Error { get; set; }
        public List<IssuedCardDTO> Cards { get; set; } = new();
    }
}
