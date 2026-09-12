using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.UserManagment;

namespace Hassa_Backend.Models.Entities.Store;

/// <summary>
/// One row per activated BeIN Connect subscription. <see cref="OrderItemId"/> is unique -
/// activation is one-shot per order item (see BeinConnectService.ActivateAsync).
/// </summary>
public class BeinConnectSubscription : BaseEntity
{
    public Guid OrderItemId { get; set; }
    public OrderItem OrderItem { get; set; } = default!;

    public Guid UserId { get; set; }
    public User User { get; set; } = default!;

    public string PlanId { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public int ProvinceId { get; set; }

    // Full upstream subscription object, retained as JSON because the provider may add fields.
    // The row's existence (keyed by OrderItemId) is the activation record; this is only kept for
    // display/re-hydration of the original provider response.
    public string SubscriptionResponseJson { get; set; } = string.Empty;
}
