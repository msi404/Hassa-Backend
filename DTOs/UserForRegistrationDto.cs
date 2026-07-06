using System.ComponentModel.DataAnnotations;

namespace Hassa_Backend.DTOs;

public record UserForRegistrationDto(
 string? FirstName,
 string? LastName,
 [Required(ErrorMessage = "Username is required")]
 string? UserName,
 [Required(ErrorMessage = "Password is required")]
 string? Password,
 string? Email,
 string? PhoneNumber,
 ICollection<string>? Roles
)
{
    public UserForRegistrationDto() : this(FirstName: string.Empty, LastName: string.Empty, UserName: string.Empty, Password: string.Empty, Email: string.Empty, PhoneNumber: string.Empty, new List<string>())
    {
    }
}