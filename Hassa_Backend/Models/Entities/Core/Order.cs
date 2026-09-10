using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class Order : BaseEntity
{
    public string OrderNumber { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public User User { get; set; } = default!;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;

    public string Currency { get; set; } = string.Empty;
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal PromotionDiscountAmount { get; private set; }
    public decimal OfferDiscountAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal DeliveryFee { get; private set; }
    public decimal TotalAmount { get; private set; }

    public string? ExternalReference { get; set; }

    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();

    public string Comments { get; set; } = string.Empty;
    public string? RecipientName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AdditionalPhoneNumber { get; set; }
    public DeliveryTimeSlot? PreferredDeliveryTime { get; set; }
    public string? Note { get; set; }
    public Guid? DeliveryAddressId { get; set; }
    public ClientAddress? DeliveryAddress { get; set; }
    public Guid? PaymentId { get; set; }
    public Payment? Payment { get; set; }

    public Guid? PromotionId { get; set; }
    public Promotion? Promotion { get; set; }
    public Guid? OfferId { get; private set; }
    public Offer? Offer { get; private set; }
    public Guid? DeliveryId { get; set; }
    public Delivery? Delivery { get; set; }

    public static string GenerateNumber()
        => $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..24];

    public void RecalculateTotals()
    {
        Subtotal = OrderItems.Sum(i => i.Subtotal);
        OfferDiscountAmount = OrderItems.Sum(i => i.OfferDiscountAmount);
        DiscountAmount = OrderItems.Sum(i => i.DiscountAmount) + PromotionDiscountAmount;
        TaxAmount = OrderItems.Sum(i => i.TaxAmount);
        TotalAmount = Math.Max(0, Subtotal - DiscountAmount + TaxAmount + DeliveryFee);
    }

    public void SetDeliveryFee(decimal deliveryFee)
    {
        DeliveryFee = Math.Max(0, deliveryFee);
        RecalculateTotals();
    }

    public void ApplyPromotion(Guid promotionId, decimal discountAmount)
    {
        if (OfferId.HasValue)
            throw new InvalidOperationException("Promo codes cannot be combined with an offer.");

        PromotionId = promotionId;
        PromotionDiscountAmount = Math.Max(0, discountAmount);
        RecalculateTotals();
    }

    public void ClearPromotion()
    {
        PromotionId = null;
        Promotion = null;
        PromotionDiscountAmount = 0;
        RecalculateTotals();
    }

    public void ApplyOffer(Guid offerId, IReadOnlyDictionary<Guid, decimal> discountByProductId)
    {
        ClearPromotion();

        OfferId = offerId;
        Offer = null;
        foreach (var item in OrderItems)
        {
            var amount = discountByProductId.GetValueOrDefault(item.ProductId);
            item.ApplyOfferDiscount(amount);
        }

        OfferDiscountAmount = OrderItems.Sum(i => i.OfferDiscountAmount);
        RecalculateTotals();
    }

    public void ClearOffer()
    {
        OfferId = null;
        Offer = null;
        OfferDiscountAmount = 0;
        foreach (var item in OrderItems)
            item.ClearOfferDiscount();
        RecalculateTotals();
    }

    public void ClearDeliveryInformation()
    {
        RecipientName = null;
        PhoneNumber = null;
        AdditionalPhoneNumber = null;
        PreferredDeliveryTime = null;
        Note = null;
        DeliveryAddressId = null;
        DeliveryAddress = null;
        SetDeliveryFee(0);
    }

    public OrderItem AddOrIncrementItem(Product product, int quantity)
    {
        ClearOffer();
        PromotionId = null;
        Promotion = null;
        PromotionDiscountAmount = 0;
        DeliveryFee = 0;
        var existing = OrderItems.FirstOrDefault(i => i.ProductId == product.Id);
        if (existing is null)
        {
            existing = OrderItem.FromProduct(product, quantity);
            existing.OrderId = Id;
            existing.Order = this;
            OrderItems.Add(existing);
        }
        else
            existing.IncreaseQuantity(quantity);

        RecalculateTotals();
        return existing;
    }

    public void SetItemQuantity(Guid orderItemId, int quantity)
    {
        ClearOffer();
        PromotionId = null;
        Promotion = null;
        PromotionDiscountAmount = 0;
        DeliveryFee = 0;
        var item = OrderItems.FirstOrDefault(i => i.Id == orderItemId);
        if (item is null) return;

        if (quantity <= 0)
            OrderItems.Remove(item);
        else
            item.SetQuantity(quantity);

        RecalculateTotals();
    }

    public void RemoveItem(Guid orderItemId)
    {
        ClearOffer();
        PromotionId = null;
        Promotion = null;
        PromotionDiscountAmount = 0;
        DeliveryFee = 0;
        var item = OrderItems.FirstOrDefault(i => i.Id == orderItemId);
        if (item is null) return;

        OrderItems.Remove(item);
        RecalculateTotals();
    }
}
