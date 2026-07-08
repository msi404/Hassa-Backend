using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    public class ApplicationRole : IdentityRole<Guid>
    {
        public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    }
}
