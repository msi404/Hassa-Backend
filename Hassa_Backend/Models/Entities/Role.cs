namespace Hassa_Backend.Models.Entities;

public class Role : BaseEntity
{
    public string Name { get; set; }
    public ICollection<RolePermission> Permissions { get; set; }
}