using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    public class RolePermission : BaseEntity
    {
        public Guid RoleId { get; set; }
        [JsonIgnore] public ApplicationRole? Role { get; set; }
        public Guid PermissionId { get; set; }
        [JsonIgnore] public Permission? Permission { get; set; }
    }
}
