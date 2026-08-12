using Hassa_Backend.Models.Entities.UserManagment;

namespace Hassa_Backend.Models.DTOs.UserManagment;

public sealed class ProfileDTO
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public Gender Gender { get; set; }
    public DateOnly? Birthday { get; set; }
    public string? ImageUrl { get; set; }
}

public sealed class ProfileUpdateDTO
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public Gender? Gender { get; set; }
    public DateOnly? Birthday { get; set; }
}

public sealed class ProfileUpdatePhotoDTO
{
    public string ImageUrl { get; set; } = string.Empty;
}
