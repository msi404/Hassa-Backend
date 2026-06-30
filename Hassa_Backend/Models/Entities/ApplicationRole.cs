using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Models.Entities
{
    public class ApplicationRole : IdentityRole<Guid>
    {
        public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();


    }
}
