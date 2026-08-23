using System.Security.Claims;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Helpers;

public static class CurrentUser
{
    private static IHttpContextAccessor? _httpContextAccessor;

    public static void Configure(IHttpContextAccessor accessor)
    {
        _httpContextAccessor = accessor;
    }

    public static async Task<User?> GetAsync()
    {
        var httpContext = _httpContextAccessor?.HttpContext;
        if (httpContext == null)
            return null;

        var userIdClaim = httpContext.User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !Guid.TryParse(userIdClaim.Value, out var userId))
            return null;

        var userManager = httpContext.RequestServices
            .GetRequiredService<UserManager<User>>();

        return await userManager.FindByIdAsync(userId.ToString());
    }

    public static Guid? GetUserId()
    {
        var id = _httpContextAccessor?.HttpContext?
            .User.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(id, out var guid) ? guid : null;
    }

    public static bool IsMobileUser()
    {
        var platform = _httpContextAccessor?.HttpContext?
            .User.FindFirstValue(JwtToken.ClientPlatformClaimType);

        return string.Equals(platform, nameof(ClientPlatform.Mobile), StringComparison.OrdinalIgnoreCase);
    }

}