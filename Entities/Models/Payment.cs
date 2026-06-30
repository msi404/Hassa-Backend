using Hassa_Backend.Enums;

namespace Hassa_Backend.Entities.Models;

public class Payment : BaseEntity
{
    public PaymentType PaymentType { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public string Gateway { get; set; }
    public string PaymentId { get; set; }
    public string ErrorMessage { get; set; }
    public string GatewayResponse { get; set; }
}