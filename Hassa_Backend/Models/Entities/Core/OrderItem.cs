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
    public decimal TaxAmount { get; private set; }
    public decimal TotalPrice { get; private set; }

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

    private void Recalculate()
    {
        Subtotal = UnitPrice * Quantity;
        DiscountAmount = UnitDiscount * Quantity;
        TaxAmount = UnitTax * Quantity;
        TotalPrice = Subtotal - DiscountAmount + TaxAmount;
    }
}
