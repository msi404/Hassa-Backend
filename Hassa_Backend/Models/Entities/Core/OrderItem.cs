using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = default!;

    public string ServiceCode { get; private set; } = string.Empty;
    public ItemType ItemType { get; private set; }
    public string ExternalItemId { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;

    public int Quantity { get; private set; }
    public string Currency { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal TotalPrice { get; private set; }

    public string HoldId { get; private set; } = string.Empty;

    private OrderItem() { }

    public OrderItem(
        string serviceCode,
        ItemType itemType,
        string externalItemId,
        string name,
        int quantity,
        decimal unitPrice,
        decimal discountAmount,
        decimal taxAmount,
        string currency,
        string holdId)
    {
        Id = Guid.NewGuid();
        CreatedAt = DateTime.UtcNow;

        ServiceCode = serviceCode;
        ItemType = itemType;
        ExternalItemId = externalItemId;
        Name = name;
        Quantity = quantity;
        Currency = currency;
        UnitPrice = unitPrice;
        DiscountAmount = discountAmount;
        TaxAmount = taxAmount;
        Subtotal = unitPrice * quantity;
        TotalPrice = Subtotal - discountAmount + taxAmount;
        HoldId = holdId;
    }
}
