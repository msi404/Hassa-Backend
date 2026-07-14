using System.ComponentModel.DataAnnotations;
namespace Hassa_Backend.Models.DTOs.Auth
{
    public class LoginReqDTO
    {
        public string? Username { get; set; }
        public string? phoneNumber { get; set; }
        public required string Password { get; set; }
    }
}
