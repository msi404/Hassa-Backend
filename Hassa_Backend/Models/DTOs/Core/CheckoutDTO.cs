using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class CheckoutItemRequest
    {
        public string ServiceCode { get; set; } = string.Empty;
        public ItemType ItemType { get; set; }
        public string ExternalItemId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
    }

    public class CheckoutRequest
    {
        public string Currency { get; set; } = string.Empty;
        public PaymentType PaymentType { get; set; }
        public string Gateway { get; set; } = string.Empty;
        public List<CheckoutItemRequest> Items { get; set; } = new();
    }

    public class FulfilledItemResponse
    {
        public string ExternalItemId { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string? Reference { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class CheckoutResponse
    {
        public OrderDTO Order { get; set; } = default!;
        public PaymentStatus PaymentStatus { get; set; }
        public List<FulfilledItemResponse> FulfilledItems { get; set; } = new();
        public bool FulfillmentSucceeded { get; set; }
        public string? FulfillmentError { get; set; }
    }
}
