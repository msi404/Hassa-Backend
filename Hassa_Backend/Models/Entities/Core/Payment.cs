using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class Payment : BaseEntity
{
    public PaymentType PaymentType { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public string Gateway { get; set; } = string.Empty;
    public string PaymentId { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string GatewayResponse { get; set; } = string.Empty;

}
// needs more inhancemants please contact me for more info 