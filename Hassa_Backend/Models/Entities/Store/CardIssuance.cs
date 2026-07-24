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

    public string BulkOrderId { get; set; } = string.Empty;
    public string ReferenceId { get; set; } = string.Empty;

    public string EncryptedSerial { get; set; } = string.Empty;
    public string SerialCode { get; set; } = string.Empty;
    public string? ValidTo { get; set; }

    public CardIssuanceStatus Status { get; set; } = CardIssuanceStatus.Pending;
}
