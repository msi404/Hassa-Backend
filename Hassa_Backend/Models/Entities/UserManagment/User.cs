using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Http.Logging;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    public class User : IdentityUser<Guid>
    {
        public string FullName { get; set; } = string.Empty;
        public UserState State { get; set; } = UserState.InActive;
        public string? FcmToken { get; set; }
        public bool IsOTPActivated { get; set; } = false;

        public Gender Gender {  get; set; }

        public DateOnly? Birthday { get; set; }

        public string? ImageUrl { get; set; }


        public ICollection<ClientAddress> Address { get; set; } = new List<ClientAddress>();
    }

    public enum Gender
    {
        Male, Female
    }
}
