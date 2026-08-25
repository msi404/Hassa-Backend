using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Store;

public class CardIssuance : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid OrderItemId { get; set; }
    public OrderItem OrderItem { get; set; } = default!;

    public Guid ProductId { get; set; }
    public int ApiProductId { get; set; }
    public ProductSource Source { get; set; } = ProductSource.LikeCard;

    /// Stable zero-based slot within the order item's dynamic quantity. This makes fulfillment
    /// idempotent without imposing a fixed per-product quantity limit.
    public int UnitIndex { get; set; }

    public string BulkOrderId { get; set; } = string.Empty;
    public string ReferenceId { get; set; } = string.Empty;

    public string EncryptedSerial { get; set; } = string.Empty;

    /// No longer written to. The redeemable code is decrypted from EncryptedSerial on demand
    /// (see FulfillmentService.DecryptForDisplay) rather than persisted in plaintext - kept here
    /// only so historical rows written before this change stay readable.
    public string SerialCode { get; set; } = string.Empty;
    public string? ValidTo { get; set; }

    public CardIssuanceStatus Status { get; set; } = CardIssuanceStatus.Pending;
}
