using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.UserManagment;

public sealed class UserPaymentMethodDTO
{
    public Guid Id { get; set; }
    public PaymentType PaymentType { get; set; }
    public PaymentProvider Provider { get; set; }
    public string? LastFour { get; set; }
    public string? CardBrand { get; set; }
    public bool IsDefault { get; set; }
    public DateTime? CreatedAt { get; set; }
}
