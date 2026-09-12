using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Models.Entities.Core;

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = default!;

    public Guid ProductId { get; private set; }
    public Product Product { get; set; } = default!;

    public string Name { get; private set; } = string.Empty;
    public string Currency { get; private set; } = string.Empty;

    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal UnitDiscount { get; private set; }
    public decimal UnitTax { get; private set; }

    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal OfferDiscountAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal TotalPrice { get; private set; }

    // One opaque provider hold per reserved unit. This is deliberately not included in the
    // public OrderItemDTO; reservation ownership and lifecycle stay on the backend.
    public List<string> ProviderReservationIds { get; private set; } = [];
    public DateTime? ReservedAt { get; private set; }

    // Full upstream subscription object, retained as JSON because the provider may add fields.
    // It is only exposed through the authenticated beIN activation flow.
    public string? BeinSubscriptionJson { get; set; }

    public BeinConnectSubscription? BeinConnectSubscription { get; set; }

    private OrderItem() { }

    public static OrderItem FromProduct(Product product, int quantity)
    {
        var item = new OrderItem
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            ProductId = product.Id,
            Name = product.Title,
            Currency = product.Currency,
            UnitPrice = product.Price,
            UnitDiscount = product.DiscountAmount,
            UnitTax = product.TaxAmount
        };
        item.SetQuantity(quantity);
        return item;
    }

    public void SetQuantity(int quantity)
    {
        Quantity = quantity;
        Recalculate();
    }

    public void IncreaseQuantity(int by)
    {
        Quantity += by;
        Recalculate();
    }

    public void AddProviderReservations(IEnumerable<string> reservationIds)
    {
        var ids = reservationIds.Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
        if (ids.Count == 0)
            return;

        ProviderReservationIds.AddRange(ids);
        ReservedAt = DateTime.UtcNow;
    }

    public void ApplyOfferDiscount(decimal amount)
    {
        var productDiscount = UnitDiscount * Quantity;
        var availableAmount = Math.Max(0, Subtotal - productDiscount);
        OfferDiscountAmount = Math.Min(Math.Max(0, amount), availableAmount);
        Recalculate();
    }

    public void ClearOfferDiscount()
    {
        OfferDiscountAmount = 0;
        Recalculate();
    }

    public void TrimProviderReservations(int quantity)
    {
        var keep = Math.Max(0, quantity);
        if (ProviderReservationIds.Count > keep)
            ProviderReservationIds.RemoveRange(keep, ProviderReservationIds.Count - keep);

        if (ProviderReservationIds.Count == 0)
            ReservedAt = null;
    }

    private void Recalculate()
    {
        Subtotal = UnitPrice * Quantity;
        var productDiscount = UnitDiscount * Quantity;
        OfferDiscountAmount = Math.Min(OfferDiscountAmount, Math.Max(0, Subtotal - productDiscount));
        DiscountAmount = productDiscount + OfferDiscountAmount;
        TaxAmount = UnitTax * Quantity;
        TotalPrice = Math.Max(0, Subtotal - DiscountAmount + TaxAmount);
    }
}
