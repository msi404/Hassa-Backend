using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Accounting;

public sealed class DashboardCustomerDTO
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? ImageUrl { get; set; }
}

public class DashboardLinkedRecordDTO : BaseDTO
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class DashboardOrderDetailsDTO : DashboardLinkedRecordDTO
{
    public string OrderNumber { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public DashboardCustomerDTO? Customer { get; set; }
    public OrderStatus Status { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal PromotionDiscountAmount { get; set; }
    public decimal OfferDiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal TotalAmount { get; set; }
    public string? ExternalReference { get; set; }
    public string Comments { get; set; } = string.Empty;
    public string? RecipientName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AdditionalPhoneNumber { get; set; }
    public DeliveryTimeSlot? PreferredDeliveryTime { get; set; }
    public string? Note { get; set; }
    public Guid? DeliveryAddressId { get; set; }
    public DashboardOrderAddressDTO? DeliveryAddress { get; set; }
    public Guid? DeliveryId { get; set; }
    public DashboardOrderDeliveryDTO? Delivery { get; set; }
    public Guid? PaymentId { get; set; }
    public DashboardOrderPaymentDTO? Payment { get; set; }
    public Guid? PromotionId { get; set; }
    public DashboardOrderPromotionDTO? Promotion { get; set; }
    public Guid? OfferId { get; set; }
    public DashboardOrderOfferDTO? Offer { get; set; }
    public List<DashboardOrderItemDTO> OrderItems { get; set; } = [];
    public List<DashboardOrderPaymentDTO> Payments { get; set; } = [];
    public List<DashboardOrderTransactionDTO> PaymentTransactions { get; set; } = [];
    public DateTime GeneratedAtUtc { get; set; }
    public IReadOnlyList<string> Notes { get; set; } =
    [
        "Order and item monetary values are stored order values. Customer, address, catalog, promotion and offer information reflects current linked records, not purchase-time snapshots.",
        "Soft-deleted linked records are included and marked. Deleted order items are historical records and must not be added to the current order totals.",
        "PaidAtUtc is the first recorded successful payment transaction, even if payment has since been refunded. Payment transaction entries are status events, not additional sales."
    ];
}

public sealed class DashboardOrderAddressDTO : DashboardLinkedRecordDTO
{
    public Guid UserId { get; set; }
    public string SecondaryPhone { get; set; } = string.Empty;
    public string AddressText { get; set; } = string.Empty;
    public string AddressPoint { get; set; } = string.Empty;
    public TimeOnly ReceiveTime { get; set; }
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public string? Notes { get; set; }
    public Guid RegionId { get; set; }
    public DashboardLocationDTO? Region { get; set; }
    public DashboardLocationDTO? Province { get; set; }
}

public sealed class DashboardLocationDTO : DashboardLinkedRecordDTO
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public sealed class DashboardOrderDeliveryDTO : DashboardLinkedRecordDTO
{
    public DeliveryStatus Status { get; set; }
    public string? Provider { get; set; }
    public string? ExternalReference { get; set; }
    public string? Notes { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
}

public sealed class DashboardOrderItemDTO : DashboardLinkedRecordDTO
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitDiscount { get; set; }
    public decimal UnitTax { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal OfferDiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalPrice { get; set; }
    public DashboardOrderProductDTO? Product { get; set; }
    public DashboardOrderSubscriptionDTO? BeinConnectSubscription { get; set; }
    public List<DashboardOrderCardDTO> Cards { get; set; } = [];
}

public sealed class DashboardOrderProductDTO : DashboardLinkedRecordDTO
{
    public string Title { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public int ApiProductId { get; set; }
    public ProductSource Source { get; set; }
    public ProductType ProductType { get; set; }
    public bool IsPublished { get; set; }
    public bool OutOfStock { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal CurrentPrice { get; set; }
    public Guid BrandId { get; set; }
    public DashboardCatalogReferenceDTO? Brand { get; set; }
    public Guid PlatformId { get; set; }
    public DashboardCatalogReferenceDTO? Platform { get; set; }
    public DashboardCatalogReferenceDTO? ParentPlatform { get; set; }
    public DashboardCatalogReferenceDTO? PlatformType { get; set; }
}

public sealed class DashboardCatalogReferenceDTO : DashboardLinkedRecordDTO
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
}

public sealed class DashboardOrderSubscriptionDTO : DashboardLinkedRecordDTO
{
    public Guid UserId { get; set; }
    public int ProvinceId { get; set; }
    public bool IsClaimed { get; set; }
    public string PhoneNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}

public sealed class DashboardOrderCardDTO : DashboardLinkedRecordDTO
{
    /// A stored code exists for this issued card; reveal may still fail if its decryption key is unavailable.
    public bool HasSerialCode { get; set; }
    public Guid OrderItemId { get; set; }
    public Guid ProductId { get; set; }
    public int ApiProductId { get; set; }
    public ProductSource Source { get; set; }
    public int UnitIndex { get; set; }
    public CardIssuanceStatus Status { get; set; }
    public string? ValidTo { get; set; }
    public string BulkOrderId { get; set; } = string.Empty;
    public string ReferenceId { get; set; } = string.Empty;
}

public sealed class DashboardOrderPaymentDTO : DashboardLinkedRecordDTO
{
    public Guid OrderId { get; set; }
    public PaymentType PaymentType { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public PaymentProvider Provider { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string ProviderReference { get; set; } = string.Empty;
    public string Gateway { get; set; } = string.Empty;
    public string ProviderPaymentId { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
}

public sealed class DashboardOrderTransactionDTO : DashboardLinkedRecordDTO
{
    public string Provider { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public string? ProviderReference { get; set; }
    public PaymentTransactionStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string? FailureReason { get; set; }
}

public sealed class DashboardOrderPromotionDTO : DashboardLinkedRecordDTO
{
    public string PromoCode { get; set; } = string.Empty;
    public DiscountType DiscountType { get; set; }
    public decimal DiscountAmount { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public bool Active { get; set; }
}

public sealed class DashboardOrderOfferDTO : DashboardLinkedRecordDTO
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImagePath { get; set; }
    public decimal DiscountPrice { get; set; }
    public bool IsActive { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public List<Guid> ProductIds { get; set; } = [];
}
