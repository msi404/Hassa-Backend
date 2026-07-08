using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    public class User : IdentityUser<Guid>
    {
        public string? ImagePath { get; set; }
        public string FullName { get; set; } = string.Empty;
        public UserState State { get; set; } = UserState.InActive;
        public string? FcmToken { get; set; }
        public bool isOTPActivated { get; set; } = false;
    }
}
