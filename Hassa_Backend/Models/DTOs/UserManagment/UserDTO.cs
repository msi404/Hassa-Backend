using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.UserManagment
{
    public class UserDTO 
    {
        public Guid Id {  get; set; }
        public string UserName { get; set; } = string.Empty;
        public string? ImagePath { get; set; }
        public string FullName { get; set; } = string.Empty;
        public UserState State { get; set; } 
        public string? FcmToken { get; set; }
        public bool isOTPActivated { get; set; }

        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;

        public ICollection<ClientAddressDTO> Addresses { get; set; } = new List<ClientAddressDTO>();



    }

    public class UserFilterDTO : BaseFilter
    {
        public string? UserName { get; set; } 
        public string? FullName { get; set; }
        public UserState? State { get; set; }
        public bool? isOTPActivated { get; set; }

        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
    }
}
