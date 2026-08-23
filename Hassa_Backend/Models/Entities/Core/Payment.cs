using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class Payment : BaseEntity
{
    public Guid OrderId { get; set; }
    public Order Order { get; set; } = default!;

    public PaymentType PaymentType { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public PaymentProvider Provider { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IQD";
    public string ProviderReference { get; set; } = string.Empty;
    public string RedirectUrl { get; set; } = string.Empty;
    public string Gateway { get; set; } = string.Empty;
    public string PaymentId { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string GatewayResponse { get; set; } = string.Empty;

    /// Durable customer consent/intent used by callbacks, manual verification, and reconciliation
    /// to decide whether a token returned by the provider may be stored.
    public bool SavePaymentMethodRequested { get; set; }
}

