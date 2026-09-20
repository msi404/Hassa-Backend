using Hassa_Backend.Data;
using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Auth;

public interface IUserAccountService
{
    Task<PagedList<UserAccountDTO>> GetAllAsync(UserAccountFilterDTO filter);
    Task<BaseResponse<UserAccountDTO>> GetByIdAsync(Guid id);
    Task<BaseResponse<UserAccountDTO>> CreateAsync(UserAccountCreateDTO dto, IEnumerable<string> callerRoles);
    Task<BaseResponse<UserAccountDTO>> UpdateAsync(Guid id, UserAccountUpdateDTO dto, IEnumerable<string> callerRoles);
    Task<BaseResponse<string>> ResetPasswordAsync(Guid id, ResetUserPasswordDTO dto, IEnumerable<string> callerRoles);
    Task<BaseResponse<bool>> DeactivateAsync(Guid id, IEnumerable<string> callerRoles);
}

/// <summary>
/// Dashboard management of Identity accounts (staff/admin users): listing, creating with an
/// initial role, updating, resetting passwords, and deactivating. A non-SuperAdmin caller can only
/// act on a role - whether granting it on create/update or acting on a user who already holds it -
/// whose entire permission set they already hold themselves (see IRolePermissionService.CanAssignRoleAsync),
/// which is what "a role lower than your own" means in this codebase's permission model.
/// </summary>
public sealed class UserAccountService(
    AppData context,
    UserManager<User> userManager,
    RoleManager<ApplicationRole> roleManager,
    IRolePermissionService rolePermissionService,
    ITokenService tokenService) : IUserAccountService
{
    public async Task<PagedList<UserAccountDTO>> GetAllAsync(UserAccountFilterDTO filter)
    {
        var query = userManager.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.UserName))
            query = query.Where(u => u.UserName != null && u.UserName.Contains(filter.UserName));
        if (!string.IsNullOrWhiteSpace(filter.FullName))
            query = query.Where(u => u.FullName.Contains(filter.FullName));
        if (!string.IsNullOrWhiteSpace(filter.Email))
            query = query.Where(u => u.Email != null && u.Email.Contains(filter.Email));
        if (!string.IsNullOrWhiteSpace(filter.PhoneNumber))
            query = query.Where(u => u.PhoneNumber != null && u.PhoneNumber.Contains(filter.PhoneNumber));
        if (filter.State.HasValue)
            query = query.Where(u => u.State == filter.State.Value);

        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            var roleId = await context.Roles
                .Where(r => r.Name == filter.Role)
                .Select(r => (Guid?)r.Id)
                .FirstOrDefaultAsync();

            query = roleId.HasValue
                ? query.Where(u => context.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId.Value))
                : query.Where(_ => false);
        }

        query = query.ApplySearch(filter.Search);
        query = string.IsNullOrWhiteSpace(filter.SortBy)
            ? query.OrderBy(u => u.UserName)
            : query.ApplySort(filter.SortBy, filter.SortDir);

        var paged = await PagedList<User>.Create(query, filter.PageNumber, filter.PageSize);
        var rolesByUser = await RolesByUserIdAsync(paged.Items.Select(u => u.Id));
        var dtos = paged.Items.Select(u => ToDto(u, rolesByUser.GetValueOrDefault(u.Id, []))).ToList();

        return new PagedList<UserAccountDTO>(dtos, paged.PageNumber, paged.PageSize, paged.TotalCount);
    }

    public async Task<BaseResponse<UserAccountDTO>> GetByIdAsync(Guid id)
    {
        var user = await userManager.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user is null)
            return BaseResponse<UserAccountDTO>.Fail("User not found.", StatusCodes.Status404NotFound);

        var roles = await userManager.GetRolesAsync(user);
        return BaseResponse<UserAccountDTO>.Success(ToDto(user, roles));
    }

    public async Task<BaseResponse<UserAccountDTO>> CreateAsync(UserAccountCreateDTO dto, IEnumerable<string> callerRoles)
    {
        var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();

        if (!await roleManager.RoleExistsAsync(dto.RoleName))
            return BaseResponse<UserAccountDTO>.Fail($"Role '{dto.RoleName}' does not exist.", StatusCodes.Status400BadRequest);

        if (!await rolePermissionService.CanAssignRoleAsync(dto.RoleName, callerRolesList))
            return BaseResponse<UserAccountDTO>.Fail(
                "You cannot create a user with a role that exceeds your own privileges.",
                StatusCodes.Status403Forbidden);

        if (await userManager.Users.AnyAsync(u => u.PhoneNumber == dto.PhoneNumber))
            return BaseResponse<UserAccountDTO>.Fail("Phone number already exists.", StatusCodes.Status400BadRequest);

        var user = new User
        {
            UserName = dto.Username,
            PhoneNumber = dto.PhoneNumber,
            Email = dto.Email,
            FullName = dto.FullName,
            State = UserState.Active
        };

        IdentityResult createResult;
        try
        {
            createResult = await userManager.CreateAsync(user, dto.Password);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            return BaseResponse<UserAccountDTO>.Fail("Phone number already exists.", StatusCodes.Status400BadRequest);
        }

        if (!createResult.Succeeded)
            return BaseResponse<UserAccountDTO>.Fail(
                "Failed to create user: " + string.Join("; ", createResult.Errors.Select(e => e.Description)),
                StatusCodes.Status400BadRequest);

        var addRoleResult = await userManager.AddToRoleAsync(user, dto.RoleName);
        if (!addRoleResult.Succeeded)
        {
            // Don't leave a role-less account behind if the role assignment failed.
            await userManager.DeleteAsync(user);
            return BaseResponse<UserAccountDTO>.Fail(
                "Failed to assign role: " + string.Join("; ", addRoleResult.Errors.Select(e => e.Description)),
                StatusCodes.Status400BadRequest);
        }

        return BaseResponse<UserAccountDTO>.Success(
            ToDto(user, [dto.RoleName]),
            "User created successfully.",
            StatusCodes.Status201Created);
    }

    public async Task<BaseResponse<UserAccountDTO>> UpdateAsync(Guid id, UserAccountUpdateDTO dto, IEnumerable<string> callerRoles)
    {
        var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();

        var user = await userManager.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null)
            return BaseResponse<UserAccountDTO>.Fail("User not found.", StatusCodes.Status404NotFound);

        var currentRoles = await userManager.GetRolesAsync(user);
        if (!await CallerOutranksTargetAsync(currentRoles, callerRolesList))
            return BaseResponse<UserAccountDTO>.Fail(
                "You cannot manage a user whose role exceeds your own privileges.",
                StatusCodes.Status403Forbidden);

        if (dto.RoleName is not null && !currentRoles.Contains(dto.RoleName, StringComparer.OrdinalIgnoreCase))
        {
            if (!await roleManager.RoleExistsAsync(dto.RoleName))
                return BaseResponse<UserAccountDTO>.Fail($"Role '{dto.RoleName}' does not exist.", StatusCodes.Status400BadRequest);

            if (!await rolePermissionService.CanAssignRoleAsync(dto.RoleName, callerRolesList))
                return BaseResponse<UserAccountDTO>.Fail(
                    "You cannot assign a role that exceeds your own privileges.",
                    StatusCodes.Status403Forbidden);

            if (currentRoles.Count > 0)
                await userManager.RemoveFromRolesAsync(user, currentRoles);
            await userManager.AddToRoleAsync(user, dto.RoleName);
        }

        if (dto.FullName is not null)
            user.FullName = dto.FullName;
        if (dto.Email is not null)
            user.Email = dto.Email;
        if (dto.PhoneNumber is not null)
            user.PhoneNumber = dto.PhoneNumber;
        if (dto.State.HasValue)
            await ApplyStateAsync(user, dto.State.Value);

        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
            return BaseResponse<UserAccountDTO>.Fail(
                "Failed to update user: " + string.Join("; ", updateResult.Errors.Select(e => e.Description)),
                StatusCodes.Status400BadRequest);

        var roles = await userManager.GetRolesAsync(user);
        return BaseResponse<UserAccountDTO>.Success(ToDto(user, roles), "User updated successfully.");
    }

    public async Task<BaseResponse<string>> ResetPasswordAsync(Guid id, ResetUserPasswordDTO dto, IEnumerable<string> callerRoles)
    {
        var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();

        var user = await userManager.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null)
            return BaseResponse<string>.Fail("User not found.", StatusCodes.Status404NotFound);

        var currentRoles = await userManager.GetRolesAsync(user);
        if (!await CallerOutranksTargetAsync(currentRoles, callerRolesList))
            return BaseResponse<string>.Fail(
                "You cannot manage a user whose role exceeds your own privileges.",
                StatusCodes.Status403Forbidden);

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var resetResult = await userManager.ResetPasswordAsync(user, token, dto.NewPassword);
        if (!resetResult.Succeeded)
            return BaseResponse<string>.Fail(
                "Failed to reset password: " + string.Join("; ", resetResult.Errors.Select(e => e.Description)),
                StatusCodes.Status400BadRequest);

        // A password reset must not leave the user's old sessions alive.
        await tokenService.RevokeAllForUserAsync(user.Id);

        return BaseResponse<string>.Success("Password reset.", "Password reset successfully.");
    }

    public async Task<BaseResponse<bool>> DeactivateAsync(Guid id, IEnumerable<string> callerRoles)
    {
        var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();

        var user = await userManager.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null)
            return BaseResponse<bool>.Fail("User not found.", StatusCodes.Status404NotFound);

        var currentRoles = await userManager.GetRolesAsync(user);
        if (!await CallerOutranksTargetAsync(currentRoles, callerRolesList))
            return BaseResponse<bool>.Fail(
                "You cannot manage a user whose role exceeds your own privileges.",
                StatusCodes.Status403Forbidden);

        await ApplyStateAsync(user, UserState.Banned);
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
            return BaseResponse<bool>.Fail(
                "Failed to deactivate user: " + string.Join("; ", updateResult.Errors.Select(e => e.Description)),
                StatusCodes.Status400BadRequest);

        return BaseResponse<bool>.Success(true, "User deactivated successfully.");
    }

    /// <summary>
    /// A non-SuperAdmin caller may only act on a user all of whose current roles they could also
    /// grant themselves - acting on someone more privileged than that is the same escalation risk
    /// as handing them that role in the first place.
    /// </summary>
    private async Task<bool> CallerOutranksTargetAsync(IList<string> targetRoles, IEnumerable<string> callerRoles)
    {
        var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();
        if (callerRolesList.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
            return true;

        foreach (var role in targetRoles)
        {
            if (!await rolePermissionService.CanAssignRoleAsync(role, callerRolesList))
                return false;
        }

        return true;
    }

    /// <summary>Sets account state and keeps lockout/session state consistent with it: anything
    /// other than Active locks the account out and kills existing sessions immediately, mirroring
    /// how role revocation already takes effect without waiting for token expiry.</summary>
    private async Task ApplyStateAsync(User user, UserState state)
    {
        user.State = state;

        if (state == UserState.Active)
        {
            user.LockoutEnd = null;
            return;
        }

        await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        await tokenService.RevokeAllForUserAsync(user.Id);
    }

    private async Task<Dictionary<Guid, List<string>>> RolesByUserIdAsync(IEnumerable<Guid> userIds)
    {
        var ids = userIds.ToList();
        if (ids.Count == 0)
            return [];

        var rows = await (
            from userRole in context.UserRoles
            join role in context.Roles on userRole.RoleId equals role.Id
            where ids.Contains(userRole.UserId) && role.Name != null
            select new { userRole.UserId, RoleName = role.Name! }
        ).ToListAsync();

        return rows
            .GroupBy(r => r.UserId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.RoleName).ToList());
    }

    private static UserAccountDTO ToDto(User user, IList<string> roles) => new()
    {
        Id = user.Id,
        UserName = user.UserName ?? string.Empty,
        FullName = user.FullName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        State = user.State,
        IsOTPActivated = user.IsOTPActivated,
        IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow,
        Roles = roles.ToList()
    };
}
