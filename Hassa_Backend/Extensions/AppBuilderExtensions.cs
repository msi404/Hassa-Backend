using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.AspNetCore.Identity;
using Scalar.AspNetCore;

namespace Hassa_Backend.Extensions
{
    public static class AppBuilderExtensions
    {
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
            app.MapOpenApi();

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
            });

            return app;
        }

    }
}
