using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Entities.Models;

public class BaseIdentity : IdentityUser
{
    public DateTime CreatedAt { get; set; }
    public DateTime UpdateAt { get; set; }
    public DateTime DeletedAt { get; set; }
    public bool IsDeleted { get; set; }
}