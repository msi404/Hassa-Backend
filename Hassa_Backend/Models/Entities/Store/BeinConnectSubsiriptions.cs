using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.UserManagment;

namespace Hassa_Backend.Models.Entities.Store;

public class BeinConnectSubscription : BaseEntity
{
    public int ProvinceId { get; set; } = 1; 
    public bool IsClaimed { get; set; } = false;
    public string PhoneNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    
    public Guid UserId { get; set; }
    public User User { get; set; } = default!;

    public string ClientName => User?.FullName ?? string.Empty;


    public Guid OrderItemId { get; set; }
    public OrderItem OrderItem { get; set; } = default!;

}