using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.UserManagment;

/// <summary>
/// Dashboard-facing shape for a manageable Identity account (staff/admin users, not the mobile
/// app's own customer-facing profile - see ProfileDTO for that). Deliberately separate from the
/// pre-existing UserDTO, which Mapster already projects into from ClientAddressDTO.User.
/// </summary>
public sealed class UserAccountDTO
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public UserState State { get; set; }
    public bool IsOTPActivated { get; set; }
    public bool IsLockedOut { get; set; }
    public List<string> Roles { get; set; } = [];
}

public sealed class UserAccountFilterDTO : BaseFilter
{
    public string? UserName { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public UserState? State { get; set; }
    public string? Role { get; set; }
}

public sealed class UserAccountCreateDTO
{
    public required string Username { get; set; }
    public required string Password { get; set; }
    public required string FullName { get; set; }
    public string? Email { get; set; }
    public required string PhoneNumber { get; set; }
    public required string RoleName { get; set; }
}

public sealed class UserAccountUpdateDTO
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public UserState? State { get; set; }

    /// <summary>When set, replaces the account's current role with this one (subject to the same
    /// privilege check as creating a user with that role).</summary>
    public string? RoleName { get; set; }
}

public sealed class ResetUserPasswordDTO
{
    public required string NewPassword { get; set; }
}
