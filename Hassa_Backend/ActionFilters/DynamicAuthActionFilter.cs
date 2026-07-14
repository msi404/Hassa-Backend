using Hassa_Backend.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Hassa_Backend.ActionFilters
{
    public class DynamicAuthActionFilter : IAsyncActionFilter
    {
        private readonly AppData _dbContext;

        public DynamicAuthActionFilter(AppData dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var controllerActionDescriptor = context.ActionDescriptor as ControllerActionDescriptor;
            if (controllerActionDescriptor == null)
            {
                await next();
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

            string controllerName = controllerActionDescriptor.ControllerName;
            string actionName = controllerActionDescriptor.ActionName;

            string requiredPermission = $"{controllerName}.{actionName}".ToLowerInvariant();

            bool hasPermission = await HasPermission(userRoles, requiredPermission);

            if (!hasPermission)
            {
                context.Result = new ForbidResult();
                return;
            }

            await next();
        }

        private async Task<bool> HasPermission(List<string> roles, string requiredPermission)
        {
            return await _dbContext.Roles
                .AsNoTracking()
                .Where(r => roles.Contains(r.Name))
                .SelectMany(r => r.RolePermissions)
                .Select(rp => rp.Permission)
                .AnyAsync(p => p.FullName == requiredPermission);
        }
    }
}
