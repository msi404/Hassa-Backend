using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Hassa_Backend.ActionFilters
{
    public class DynamicAuthActionFilter : IAsyncAuthorizationFilter
    {
        private readonly AppData _dbContext;

        public DynamicAuthActionFilter(AppData dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
                return;

            var controllerActionDescriptor = context.ActionDescriptor as ControllerActionDescriptor;
            if (controllerActionDescriptor == null)
            {
                context.Result = new ForbidResult();
                return;
            }

            var user = context.HttpContext.User;

            if (!user.Identity?.IsAuthenticated ?? true)
            {
                context.Result = new UnauthorizedResult();
                return;
            }

            var userRoles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

            if (userRoles.Count == 0)
            {
                context.Result = new ForbidResult();
                return;
            }

            // SuperAdmin must be able to bootstrap and repair the permission matrix. JWT role
            // claims are checked against the user's current database roles during authentication.
            if (userRoles.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
                return;

            var controllerName = controllerActionDescriptor.ControllerName;
            var actionName = controllerActionDescriptor.ActionName;

            var requiredPermission = $"{controllerName}.{actionName}".ToLowerInvariant();

            var hasPermission = await HasPermission(userRoles, requiredPermission);

            if (!hasPermission)
            {
                context.Result = new ForbidResult();
                return;
            }

        }

        private async Task<bool> HasPermission(List<string> roles, string requiredPermission)
        {
            return await _dbContext.Roles
                .AsNoTracking()
                .Where(r => r.Name != null && roles.Contains(r.Name))
                .SelectMany(r => r.RolePermissions)
                .Select(rp => rp.Permission)
                .AnyAsync(permission => permission != null && permission.FullName == requiredPermission);
        }
    }
}
