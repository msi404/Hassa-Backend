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
    public string? TokenType { get; set; }
    public DateTime? TokenExpiresAt { get; set; }
    public DateTime? CreatedAt { get; set; }
}

public sealed class UserPaymentMethodStatusDTO
{
    public Guid Id { get; set; }
    public PaymentProvider Provider { get; set; }
    public UserPaymentMethodStatus Status { get; set; }
    public bool IsReady => Status == UserPaymentMethodStatus.Active;
    public string? FailureReason { get; set; }
    public UserPaymentMethodDTO? PaymentMethod { get; set; }
}
