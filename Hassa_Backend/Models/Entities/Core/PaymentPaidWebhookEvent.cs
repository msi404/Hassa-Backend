namespace Hassa_Backend.Models.Entities.Core;

public sealed class PaymentPaidWebhookEvent : BaseEntity
{
    // Id is also the payment ID: one durable event per paid payment.
    public string Payload { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public int? LastStatusCode { get; set; }
}
