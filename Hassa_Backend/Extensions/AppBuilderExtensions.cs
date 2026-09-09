using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

namespace Hassa_Backend.Extensions
{
    public static class AppBuilderExtensions
    {
        /// <summary>
        /// Applies pending migrations before local or test data seeders query the
        /// database. Production migrations remain an explicit deployment step.
        /// </summary>
        public static async Task<WebApplication> UseDatabaseMigrations(this WebApplication app)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppData>();
            await context.Database.MigrateAsync();

            return app;
        }

        public static async Task<WebApplication> UseSeeder(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<AppData>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

            var seeder = new Seeder(context, userManager, roleManager);

            await seeder.SeedSuperAdmin("osama", "123456");

            return app;
        }

        public static async Task<WebApplication> UseDomainSeeder(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<AppData>();

            var seeder = new DomainSeeder(context);
            await seeder.SeedAsync();

            return app;
        }

        /// Fills every domain table with demo rows. Development only - it creates
        /// fake users, orders and payments.
        public static async Task<WebApplication> UseDemoDataSeeder(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<AppData>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

            var seeder = new DemoDataSeeder(context, userManager);
            await seeder.SeedAsync();

            return app;
        }

        /// <summary>
        /// Seeds only the stable fixture data needed by the API end-to-end tests.
        /// This is deliberately limited to the Testing environment (see Program.cs).
        /// </summary>
        public static async Task<WebApplication> UseE2eDataSeeder(this WebApplication app)
        {
            using var scope = app.Services.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<AppData>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            var seeder = new E2eDataSeeder(context, userManager, roleManager);
            await seeder.SeedAsync();

            return app;
        }

        /// Grants every discovered controller/action permission to the given role -
        /// the same work the RolePermission/AllPermsToAdmin endpoint does, run at startup.
        /// Skipped once permissions exist so repeat startups stay cheap.
        public static async Task<WebApplication> UseSeedRolePermissions(this WebApplication app, string roleName)
        {
            using var scope = app.Services.CreateScope();

            var context = scope.ServiceProvider.GetRequiredService<AppData>();
            if (await context.Permissions.AnyAsync())
                return app;

            var actionProvider = scope.ServiceProvider.GetRequiredService<IActionDescriptorCollectionProvider>();
            var rolePermissionService = scope.ServiceProvider.GetRequiredService<IRolePermissionService>();

            var actions = actionProvider.ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>()
                .Select(a => new { a.ControllerName, a.ActionName })
                .Distinct()
                .ToList();

            foreach (var action in actions)
                await rolePermissionService.AssignPermissionToRoleAsync(roleName, action.ControllerName, action.ActionName);

            return app;
        }

        /// <summary>
        /// Assigns a limited permission set to a role. This is used by isolated test fixtures
        /// that need customer actions without granting access to dashboard actions.
        /// </summary>
        public static async Task<WebApplication> UseSeedSelectedRolePermissions(
            this WebApplication app,
            string roleName,
            IEnumerable<(string Controller, string Action)> actions)
        {
            using var scope = app.Services.CreateScope();
            var rolePermissionService = scope.ServiceProvider.GetRequiredService<IRolePermissionService>();

            foreach (var action in actions.Distinct())
                await rolePermissionService.AssignPermissionToRoleAsync(roleName, action.Controller, action.Action);

            return app;
        }

        public static async Task<WebApplication> UseIdentitySeedRoles(
            this WebApplication app,
            params string[] roles)
        {
            using var scope = app.Services.CreateScope();

            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new ApplicationRole { Name = role });
                }
            }

            return app;
        }

        public static WebApplication UseAuth(this WebApplication app)
        {
            app.UseRateLimiter();
            app.UseAuthentication();
            app.UseAuthorization();
            return app;
        }
        public static IApplicationBuilder UseFirbase(this IApplicationBuilder app)
        {
            FirebaseApp.Create(new AppOptions()
            {
                Credential = GoogleCredential.FromFile("a3mal-plus-firebase-adminsdk-fbsvc-ba7b554e33.json"),
            });

            return app;
        }
        public static WebApplication UseCustomScalar(this WebApplication app)
        {
            app.MapOpenApi().AllowAnonymous();

            app.MapScalarApiReference(options =>
            {
                options
                    .WithTitle("Hassa API")
                    .WithOpenApiRoutePattern("/openapi/{documentName}.json")
                    .AddDocument("app", "Hassa App API")
                    .AddDocument("dashboard", "Hassa Dashboard API")
                    .WithPreferredScheme("Bearer")
                    .WithTheme(ScalarTheme.DeepSpace)
                    .WithDownloadButton(true);
            }).AllowAnonymous();

            return app;
        }

    }
}
