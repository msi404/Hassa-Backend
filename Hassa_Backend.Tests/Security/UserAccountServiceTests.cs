using Hassa_Backend.Data;
using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hassa_Backend.Tests.Security;

// "A role lower than your own, unless SuperAdmin" is enforced via IRolePermissionService's
// permission-subset check (see CanAssignRoleAsync), reused for creating a user with a role,
// changing a user's role, and acting (update/reset-password/deactivate) on a user who already
// holds a role - these tests exercise that gate through UserAccountService, the dashboard Users
// page's backing service.
public sealed class UserAccountServiceTests
{
    private const string Password = "Correct#Horse9";

    [Fact]
    public async Task Create_allows_a_role_whose_permissions_are_a_subset_of_the_callers()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();

        var response = await fixture.Service.CreateAsync(
            new UserAccountCreateDTO
            {
                Username = "new.manager",
                Password = Password,
                FullName = "New Manager",
                PhoneNumber = "7701111111",
                RoleName = "Manager"
            },
            callerRoles: ["Admin"]);

        Assert.True(response.IsSuccess);
        Assert.Equal(StatusCodes.Status201Created, response.StateCode);
        Assert.Equal(["Manager"], response.Data!.Roles);
    }

    [Fact]
    public async Task Create_denies_a_role_that_exceeds_the_callers_own_privileges()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();

        var response = await fixture.Service.CreateAsync(
            new UserAccountCreateDTO
            {
                Username = "new.admin",
                Password = Password,
                FullName = "New Admin",
                PhoneNumber = "7701111112",
                RoleName = "Admin"
            },
            callerRoles: ["Manager"]);

        Assert.False(response.IsSuccess);
        Assert.Equal(StatusCodes.Status403Forbidden, response.StateCode);
        Assert.False(await fixture.UserManager.Users.AnyAsync(u => u.UserName == "new.admin"));
    }

    [Fact]
    public async Task Create_allows_superadmin_to_grant_any_role()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();

        var response = await fixture.Service.CreateAsync(
            new UserAccountCreateDTO
            {
                Username = "new.admin2",
                Password = Password,
                FullName = "New Admin",
                PhoneNumber = "7701111113",
                RoleName = "Admin"
            },
            callerRoles: [Roles.SuperAdmin]);

        Assert.True(response.IsSuccess);
        Assert.Equal(["Admin"], response.Data!.Roles);
    }

    [Fact]
    public async Task Update_denies_acting_on_a_user_whose_role_exceeds_the_callers_privileges()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();
        var admin = await fixture.CreateUserInRoleAsync("existing.admin", "7701111114", "Admin");

        var response = await fixture.Service.UpdateAsync(
            admin.Id,
            new UserAccountUpdateDTO { FullName = "Renamed" },
            callerRoles: ["Manager"]);

        Assert.False(response.IsSuccess);
        Assert.Equal(StatusCodes.Status403Forbidden, response.StateCode);
    }

    [Fact]
    public async Task Update_allows_a_manager_to_edit_a_user_with_an_equal_or_lower_role()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();
        var managed = await fixture.CreateUserInRoleAsync("existing.manager", "7701111115", "Manager");

        var response = await fixture.Service.UpdateAsync(
            managed.Id,
            new UserAccountUpdateDTO { FullName = "Renamed Manager" },
            callerRoles: ["Manager"]);

        Assert.True(response.IsSuccess);
        Assert.Equal("Renamed Manager", response.Data!.FullName);
    }

    [Fact]
    public async Task ResetPassword_denies_when_the_target_outranks_the_caller()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();
        var admin = await fixture.CreateUserInRoleAsync("reset.admin", "7701111116", "Admin");

        var response = await fixture.Service.ResetPasswordAsync(
            admin.Id,
            new ResetUserPasswordDTO { NewPassword = "Another#Pass9" },
            callerRoles: ["Manager"]);

        Assert.False(response.IsSuccess);
        Assert.Equal(StatusCodes.Status403Forbidden, response.StateCode);
    }

    [Fact]
    public async Task ResetPassword_succeeds_and_revokes_existing_sessions()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();
        var managed = await fixture.CreateUserInRoleAsync("reset.manager", "7701111117", "Manager");

        var response = await fixture.Service.ResetPasswordAsync(
            managed.Id,
            new ResetUserPasswordDTO { NewPassword = "Another#Pass9" },
            callerRoles: ["Admin"]);

        Assert.True(response.IsSuccess);
        Assert.True(await fixture.UserManager.CheckPasswordAsync(managed, "Another#Pass9"));
        Assert.Equal(managed.Id, fixture.TokenService.RevokedUserId);
    }

    [Fact]
    public async Task Deactivate_locks_the_account_out_and_revokes_sessions()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.SeedHierarchyAsync();
        var managed = await fixture.CreateUserInRoleAsync("deactivate.manager", "7701111118", "Manager");

        var response = await fixture.Service.DeactivateAsync(managed.Id, callerRoles: ["Admin"]);

        Assert.True(response.IsSuccess);
        var reloaded = await fixture.UserManager.FindByIdAsync(managed.Id.ToString());
        Assert.Equal(UserState.Banned, reloaded!.State);
        Assert.True(await fixture.UserManager.IsLockedOutAsync(reloaded));
        Assert.Equal(managed.Id, fixture.TokenService.RevokedUserId);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public required UserAccountService Service { get; init; }
        public required UserManager<User> UserManager { get; init; }
        public required RoleManager<ApplicationRole> RoleManager { get; init; }
        public required IRolePermissionService RolePermissionService { get; init; }
        public required FakeTokenService TokenService { get; init; }
        public required ServiceProvider Provider { get; init; }

        public static async Task<Fixture> CreateAsync()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection();
            services.AddDbContext<AppData>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
            services.AddIdentityCore<User>(options =>
                {
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireNonAlphanumeric = true;
                    options.Password.RequiredLength = 10;
                    options.Password.RequiredUniqueChars = 4;
                })
                .AddRoles<ApplicationRole>()
                .AddEntityFrameworkStores<AppData>()
                .AddDefaultTokenProviders();

            var provider = services.BuildServiceProvider();
            var context = provider.GetRequiredService<AppData>();
            await context.Database.EnsureCreatedAsync();

            var userManager = provider.GetRequiredService<UserManager<User>>();
            var roleManager = provider.GetRequiredService<RoleManager<ApplicationRole>>();
            var rolePermissionService = new RolePermissionService(roleManager, context, userManager);
            var tokenService = new FakeTokenService();
            var service = new UserAccountService(context, userManager, roleManager, rolePermissionService, tokenService);

            return new Fixture
            {
                Service = service,
                UserManager = userManager,
                RoleManager = roleManager,
                RolePermissionService = rolePermissionService,
                TokenService = tokenService,
                Provider = provider
            };
        }

        /// <summary>Manager holds "orders.getall" only; Admin holds that plus "users.create", so
        /// Manager's permission set is a strict subset of Admin's - Admin may act on Manager,
        /// Manager may not act on Admin.</summary>
        public async Task SeedHierarchyAsync()
        {
            var trustedCaller = new[] { Roles.SuperAdmin };
            await RolePermissionService.CreateRoleAsync("Manager");
            await RolePermissionService.CreateRoleAsync("Admin");
            await RolePermissionService.AssignPermissionToRoleAsync("Manager", "orders", "getall", trustedCaller);
            await RolePermissionService.AssignPermissionToRoleAsync("Admin", "orders", "getall", trustedCaller);
            await RolePermissionService.AssignPermissionToRoleAsync("Admin", "users", "create", trustedCaller);
        }

        public async Task<User> CreateUserInRoleAsync(string username, string phoneNumber, string role)
        {
            var user = new User { UserName = username, PhoneNumber = phoneNumber, Email = $"{username}@example.test" };
            var result = await UserManager.CreateAsync(user, Password);
            Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
            await UserManager.AddToRoleAsync(user, role);
            return user;
        }

        public ValueTask DisposeAsync()
        {
            Provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeTokenService : ITokenService
    {
        public Guid? RevokedUserId { get; private set; }

        public Task<TokenPairDTO> IssuePairAsync(User user, string role, ClientPlatform platform, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<BaseResponse<TokenPairDTO>> RefreshAsync(string refreshToken, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task RevokeAsync(string refreshToken, CancellationToken ct = default) => Task.CompletedTask;

        public Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
        {
            RevokedUserId = userId;
            return Task.CompletedTask;
        }
    }
}
