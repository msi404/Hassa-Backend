namespace Hassa_Backend.Models.Entities.UserManagment;

public class UserRole : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; }
    public Guid RoleId { get; set; }
    public ApplicationRole Role { get; set; }
}