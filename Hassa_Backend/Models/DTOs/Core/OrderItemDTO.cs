using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class OrderItemDTO : BaseDTO
    {
        public Guid OrderId { get; set; }
        public Guid ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ProductImagePath { get; set; }
        public int Quantity { get; set; }
        /// <summary>
        /// Current product quantity limit, populated in cart responses. Values at or below zero
        /// mean unlimited; null means the limit was not loaded for this response.
        /// </summary>
        public decimal? CartLimit { get; set; }
        public string Currency { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal OfferDiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalPrice { get; set; }
        public decimal? ActualPrice { get; set; }
        public string? ActualCurrency { get; set; }
        public CartItemCatalogSummaryDTO? PlatformType { get; set; }
        public CartItemCatalogSummaryDTO? Platform { get; set; }
        public CartItemCatalogSummaryDTO? PlatformLeaf { get; set; }
        public BeinConnectSubscriptionDTO? BeinConnectSubscription { get; set; }
    }

    public sealed class CartItemCatalogSummaryDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Color1 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Color2 { get; set; }
    }
}
