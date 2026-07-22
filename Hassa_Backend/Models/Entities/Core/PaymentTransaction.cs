using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class PaymentTransaction : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = default!;

    public string Provider { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public string? ProviderReference { get; set; }
    public PaymentTransactionStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string? RequestPayload { get; set; }
    public string? ResponsePayload { get; set; }
    public string? FailureReason { get; set; }
}
