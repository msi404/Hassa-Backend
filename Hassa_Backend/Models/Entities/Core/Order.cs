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
    public decimal TaxAmount { get; private set; }
    public decimal TotalAmount { get; private set; }

    public string? ExternalReference { get; set; }

    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();

    public string Comments { get; set; } = string.Empty;
    public Guid? PaymentId { get; set; }
    public Payment? Payment { get; set; }

    public Guid? PromotionId { get; set; }
    public Promotion? Promotion { get; set; }
    public Guid? DeliveryId { get; set; }
    public Delivery? Delivery { get; set; }

    public void RecalculateTotals()
    {
        Subtotal = OrderItems.Sum(i => i.Subtotal);
        DiscountAmount = OrderItems.Sum(i => i.DiscountAmount);
        TaxAmount = OrderItems.Sum(i => i.TaxAmount);
        TotalAmount = OrderItems.Sum(i => i.TotalPrice);
    }
}
