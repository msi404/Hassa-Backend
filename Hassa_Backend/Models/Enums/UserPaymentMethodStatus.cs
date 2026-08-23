namespace Hassa_Backend.Models.Enums;

/// <summary>
/// Lifecycle of a saved payment method. A row is created before the customer visits the
/// provider so the same UserPaymentMethods record tracks setup and, once activated, checkout use.
/// </summary>
public enum UserPaymentMethodStatus
{
    Active = 0,
    Pending = 1,
    Failed = 2,
    Expired = 3
}
