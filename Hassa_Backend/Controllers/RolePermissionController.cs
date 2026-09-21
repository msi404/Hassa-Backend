using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Services.Auth;
using Hassa_Backend.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using System.Security.Claims;

namespace Hassa_Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [SwaggerGroup("dashboard")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public class RolePermissionController : ControllerBase
    {
        private readonly IRolePermissionService _rolePermissionService;
        private readonly IActionDescriptorCollectionProvider _actionDescriptorCollectionProvider;

        public RolePermissionController(IRolePermissionService rolePermissionService,
            IActionDescriptorCollectionProvider actionDescriptorCollectionProvider)
        {
            _rolePermissionService = rolePermissionService;
            _actionDescriptorCollectionProvider = actionDescriptorCollectionProvider;
        }

        private List<string> CallerRoles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

        [HttpPost("create-role")]
        public async Task<IActionResult> CreateRole([FromQuery] string roleName)
        {
            try
            {
                var role = await _rolePermissionService.CreateRoleAsync(roleName);
                return Ok(new { message = "Role created successfully", role });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpPost("create-permission")]
        public async Task<IActionResult> CreatePermission([FromQuery] string subject, [FromQuery] string action)
        {
            try
            {
                var permission = await _rolePermissionService.CreatePermissionAsync(subject, action);
                return Ok(new { message = "Permission created successfully", permission });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpPost("assign-permission")]
        public async Task<IActionResult> AssignPermission([FromQuery] string roleName, [FromQuery] string subject, [FromQuery] string action)
        {
            var result = await _rolePermissionService.AssignPermissionToRoleAsync(roleName, subject, action, CallerRoles);
            if (result)
                return Ok(new { message = "Permission assigned to role" });
            return BadRequest(new { error = "Failed to assign permission to role. Either the role/permission was not found, or you do not already hold that permission yourself." });
        }

        [HttpDelete("remove-permission")]
        public async Task<IActionResult> RemovePermission([FromQuery] string roleName, [FromQuery] string subject, [FromQuery] string action)
        {
            var result = await _rolePermissionService.RemovePermissionFromRoleAsync(roleName, subject, action, CallerRoles);
            if (result)
                return Ok(new { message = "Permission removed from role" });
            return BadRequest(new { error = "Failed to remove permission from role. Either the role/permission was not found, the target role is SuperAdmin, or you do not already hold that permission yourself." });
        }

        [HttpGet("get-roles")]
        public async Task<IActionResult> GetRoles()
        {
            var roles = await _rolePermissionService.GetRoles();
            return Ok(roles);
        }

        [HttpGet("role-names")]
        public async Task<IActionResult> GetRoleNames()
        {
            var roleNames = await _rolePermissionService.GetRoleNamesAsync();
            return Ok(roleNames);
        }

        [HttpGet("get-permissions")]
        public async Task<IActionResult> Getpermissions()
        {
            var permissions = await _rolePermissionService.GetPermissions();
            return Ok(permissions);
        }

        [HttpPost("AddUserRole")]
        public async Task<IActionResult> AddUserRole([FromBody] UserAssignRoleDTO dto)
        {
            var success = await _rolePermissionService.AssignRoleToUserAsync(dto.UserId, dto.RoleName, CallerRoles);

            if (!success)
                return BadRequest("Failed to assign role. Either user or role not found, already assigned, or the role exceeds your own privileges.");

            return Ok("Role assigned successfully.");
        }

        [HttpPost("RemoveUserRole")]
        public async Task<IActionResult> RemoveUserRole([FromBody] UserAssignRoleDTO dto)
        {
            var success = await _rolePermissionService.RemoveRoleFromUserAsync(dto.UserId, dto.RoleName, CallerRoles);

            if (!success)
                return BadRequest("Failed to remove role. Either user or role not found, already removed, or the role exceeds your own privileges.");

            return Ok("Role removed successfully.");
        }

        [HttpGet("GetAllActions")]
        public IActionResult GetAllActions()
        {
            var actions = _actionDescriptorCollectionProvider.ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>()
                .Select(a => new
                {
                    Controller = a.ControllerName,
                    Action = a.ActionName,
                    Route = string.Join("/", a.AttributeRouteInfo?.Template ?? "")
                })
                .OrderBy(a => a.Controller)
                .ThenBy(a => a.Action)
                .ToList();

            return Ok(actions);
        }

        [HttpPost("AllPermsToAdmin")]
        public async Task<IActionResult> AllPermsToAdmin()
        {
            var actions = _actionDescriptorCollectionProvider.ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>()
                .Select(a => new
                {
                    Controller = a.ControllerName,
                    Action = a.ActionName,
                    Route = string.Join("/", a.AttributeRouteInfo?.Template ?? "")
                })
                .OrderBy(a => a.Controller)
                .ThenBy(a => a.Action)
                .ToList();
            var callerRoles = CallerRoles;
            var isok = new List<bool>();
            foreach (var act in actions)
            {
               var result = await _rolePermissionService.AssignPermissionToRoleAsync(Roles.SuperAdmin, act.Controller, act.Action, callerRoles);
                isok.Add(result);
            }
            return Ok(isok);
        }
    }
}
