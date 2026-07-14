using System.ComponentModel.DataAnnotations;
namespace Hassa_Backend.Models.DTOs.Auth
{
    public class RegisterDTO 
    {
        public required string Username { get; set; }
        public required string Password { get; set; }
        public required string FullName { get; set; }
        public required string Email { get; set; }
        public required string PhoneNumber { get; set; }
    }
}
