using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Auth
{
    public interface IRolePermissionService
    {
        Task<ApplicationRole> CreateRoleAsync(string roleName);
        Task<Permission> CreatePermissionAsync(string subject, string action);
        Task<bool> AssignPermissionToRoleAsync(string roleName, string subject, string action, IEnumerable<string> callerRoles);
        Task<bool> RemovePermissionFromRoleAsync(string roleName, string subject, string action, IEnumerable<string> callerRoles);
        Task<List<ApplicationRole>> GetRoles();

        /// <summary>Just the role names - no permissions, no Identity bookkeeping fields - for
        /// callers that only need to list/select a role (e.g. a role dropdown).</summary>
        Task<List<string>> GetRoleNamesAsync();
        Task<List<Permission>> GetPermissions();
        Task<bool> AssignRoleToUserAsync(Guid userId, string roleName, IEnumerable<string> callerRoles);
        Task<bool> RemoveRoleFromUserAsync(Guid userId, string roleName, IEnumerable<string> callerRoles);

        /// <summary>
        /// True when the caller may grant/act on <paramref name="roleName"/>: they are SuperAdmin,
        /// or every permission that role carries is one the caller already holds themselves. Used
        /// both to gate assigning a role and, per-role, to gate acting on a user who already holds it
        /// (creating, updating, resetting the password of, or deactivating someone more privileged
        /// than you is the same escalation risk as handing them that role in the first place).
        /// </summary>
        Task<bool> CanAssignRoleAsync(string roleName, IEnumerable<string> callerRoles);

        /// <summary>
        /// True when the caller may manage (update, reset the password of, deactivate, strip roles
        /// from) a user holding <paramref name="targetRoles"/>: the caller is SuperAdmin, or the
        /// target's combined permissions are a strict subset of the caller's. Peers with the same
        /// permissions can't manage each other, and a role-less user can't be managed (M-31).
        /// </summary>
        Task<bool> CanManageUserAsync(IEnumerable<string> targetRoles, IEnumerable<string> callerRoles);
    }

    public class RolePermissionService : IRolePermissionService
    {
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly AppData _context;
        private readonly UserManager<User> _userManager;
        public RolePermissionService(RoleManager<ApplicationRole> roleManager, AppData context, UserManager<User> usermanager)
        {
            _roleManager = roleManager;
            _context = context;
            _userManager = usermanager;
        }
        public async Task<bool> RemoveRoleFromUserAsync(Guid userId, string roleName, IEnumerable<string> callerRoles)
        {
            var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();

            if (!await CanAssignRoleAsync(roleName, callerRolesList))
                return false;

            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.Id == userId);
            if (user == null)
                return false;

            // A non-SuperAdmin may only strip roles from a user they strictly outrank, and may not
            // leave them role-less - a role-less account is what the M-31 takeover chain relied on.
            if (!callerRolesList.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
            {
                var currentRoles = await _userManager.GetRolesAsync(user);
                if (currentRoles.Count <= 1 || !await CanManageUserAsync(currentRoles, callerRolesList))
                    return false;
            }

            var result = await _userManager.RemoveFromRoleAsync(user, roleName);
            return result.Succeeded;
        }

        public async Task<bool> AssignRoleToUserAsync(Guid userId, string roleName, IEnumerable<string> callerRoles)
        {
            var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();

            if (!await CanAssignRoleAsync(roleName, callerRolesList))
                return false;

            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.Id == userId);
            if (user == null)
                return false;

            var roleExists = await _roleManager.RoleExistsAsync(roleName);
            if (!roleExists)
                return false;

            if (await _userManager.IsInRoleAsync(user, roleName))
                return true;

            var result = await _userManager.AddToRoleAsync(user, roleName);
            return result.Succeeded;
        }

        public async Task<bool> CanAssignRoleAsync(string roleName, IEnumerable<string> callerRoles)
        {
            var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();

            if (callerRolesList.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
                return true;

            // SuperAdmin's access is a hardcoded bypass elsewhere, not something reflected in
            // RolePermissions rows, so the subset check below can't be trusted to gate it.
            if (string.Equals(roleName, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
                return false;

            // A caller can only grant/act on a role that carries no more privilege than they
            // already hold themselves - otherwise any role with "assign role" (or user-management)
            // permission could hand out or affect arbitrary, more powerful roles (privilege escalation).
            var targetRolePermissions = await _context.Roles
                .AsNoTracking()
                .Where(r => r.Name == roleName)
                .SelectMany(r => r.RolePermissions)
                .Select(rp => rp.Permission)
                .Where(p => p != null)
                .Select(p => p!.FullName)
                .ToListAsync();

            var callerPermissions = await GetPermissionNamesForRolesAsync(callerRolesList);
            return targetRolePermissions.All(callerPermissions.Contains);
        }

        public async Task<bool> CanManageUserAsync(IEnumerable<string> targetRoles, IEnumerable<string> callerRoles)
        {
            var callerRolesList = callerRoles as ICollection<string> ?? callerRoles.ToList();
            if (callerRolesList.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
                return true;

            var targetRolesList = targetRoles.ToList();
            if (targetRolesList.Count == 0 ||
                targetRolesList.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
                return false;

            var targetPermissions = await GetPermissionNamesForRolesAsync(targetRolesList);
            var callerPermissions = await GetPermissionNamesForRolesAsync(callerRolesList);

            // Strict superset: everything the target can do, plus something they can't. Holding
            // the same role as the target is not enough to take over their account.
            return targetPermissions.IsSubsetOf(callerPermissions)
                && callerPermissions.Count > targetPermissions.Count;
        }

        private async Task<HashSet<string>> GetPermissionNamesForRolesAsync(IEnumerable<string> roleNames)
        {
            var names = roleNames.ToList();
            var permissions = await _context.Roles
                .AsNoTracking()
                .Where(r => r.Name != null && names.Contains(r.Name))
                .SelectMany(r => r.RolePermissions)
                .Select(rp => rp.Permission)
                .Where(p => p != null)
                .Select(p => p!.FullName)
                .ToListAsync();

            return permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        public async Task<List<ApplicationRole>> GetRoles()
        {
            return await _roleManager.Roles
                .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                .ToListAsync();
        }

        public async Task<List<string>> GetRoleNamesAsync()
        {
            return await _roleManager.Roles
                .Where(r => r.Name != null)
                .OrderBy(r => r.Name)
                .Select(r => r.Name!)
                .ToListAsync();
        }

        public async Task<List<Permission>> GetPermissions()
        {
            return await _context.Permissions
                .OrderByMostRecentlyChanged()
                .ToListAsync();

        }
        public async Task<ApplicationRole> CreateRoleAsync(string roleName)
        {
            var existingRole = await _roleManager.FindByNameAsync(roleName);
            if (existingRole != null)
                return existingRole;

            var newRole = new ApplicationRole { Name = roleName };
            var result = await _roleManager.CreateAsync(newRole);

            if (result.Succeeded)
                return newRole;

            throw new Exception("Failed to create role: " + string.Join(", ", result.Errors.Select(e => e.Description)));
        }

        public async Task<Permission> CreatePermissionAsync(string subject, string action)
        {
            var fullName = $"{subject}.{action}".ToLowerInvariant(); // normalized

            var existing = await _context.Permissions
                .FirstOrDefaultAsync(p => p.FullName.ToLower() == fullName);

            if (existing != null)
                return existing;

            var permission = new Permission
            {
                SubjectName = subject,
                ActionName = action,
                FullName = fullName
            };

            _context.Permissions.Add(permission);
            await _context.SaveChangesAsync();
            return permission;
        }

        public async Task<bool> AssignPermissionToRoleAsync(string roleName, string subject, string action, IEnumerable<string> callerRoles)
        {
            // A caller can only grant a permission they already hold themselves - otherwise
            // anyone with "assign permission" access could grant arbitrary, more powerful
            // permissions (including to their own role), which is a privilege escalation.
            if (!callerRoles.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
            {
                var requestedPermission = $"{subject}.{action}".ToLowerInvariant();
                var callerPermissions = await GetPermissionNamesForRolesAsync(callerRoles);
                if (!callerPermissions.Contains(requestedPermission))
                    return false;
            }

            var permission = await CreatePermissionAsync(subject, action);

            // Include RolePermissions when loading role
            var role = await _context.Roles
                .Include(r => r.RolePermissions)
                .FirstOrDefaultAsync(r => r.Name == roleName);


            if (role == null)
                return false;

            bool alreadyAssigned = role.RolePermissions.Any(rp => rp.PermissionId == permission.Id);
            if (alreadyAssigned)
                return true;

            var rolePermission = new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permission.Id
            };

            _context.RolePermissions.Add(rolePermission);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemovePermissionFromRoleAsync(string roleName, string subject, string action, IEnumerable<string> callerRoles)
        {
            var fullName = $"{subject}.{action}".ToLowerInvariant();

            // Same privilege-ceiling rule as AssignPermissionToRoleAsync: a caller can only act on
            // a permission they already hold themselves, and can never touch the SuperAdmin role -
            // otherwise anyone with just "remove-permission" access could strip arbitrary, more
            // powerful permissions off any role (including SuperAdmin's), which is a privilege
            // escalation / DoS risk.
            if (!callerRoles.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
            {
                if (string.Equals(roleName, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
                    return false;

                var callerPermissions = await GetPermissionNamesForRolesAsync(callerRoles);
                if (!callerPermissions.Contains(fullName))
                    return false;
            }

            var role = await _context.Roles
                .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                .FirstOrDefaultAsync(r => r.Name == roleName);

            if (role == null)
                return false;

            var rolePermission = role.RolePermissions
                .FirstOrDefault(rp => rp.Permission.FullName.ToLower() == fullName);

            if (rolePermission == null)
                return false;

            _context.RolePermissions.Remove(rolePermission);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
