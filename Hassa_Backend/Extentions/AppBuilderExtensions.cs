using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Entities;
using Microsoft.AspNetCore.Builder.Extensions;
using Microsoft.AspNetCore.Identity;
using Scalar.AspNetCore;

namespace Hassa_Backend.Extensions
{
    public static class AppBuilderExtensions
    {
        // -------------------------------
        // SEED SUPER ADMIN
        // -------------------------------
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

        // -------------------------------
        // SEED ROLES SAFELY (ASYNC)
        // -------------------------------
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

        // -------------------------------
        // AUTH MIDDLEWARE
        // -------------------------------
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
        // -------------------------------
        // CUSTOM Scalar UI
        // -------------------------------
        public static WebApplication UseCustomScalar(this WebApplication app)
        {
            // Native OpenAPI requires mapping the JSON specs route first
            app.MapOpenApi(); // Exposes /openapi/app.json and /openapi/dashboard.json

            // Map Scalar UI
            app.MapScalarApiReference(options =>
            {
                options
                    .WithTitle("A3mal + API")
                    .WithOpenApiRoutePattern("/openapi/{documentName}.json") // Maps Scalar to .NET's native JSON path
                    .AddDocument("app", "A3mal App API")
                    .AddDocument("dashboard", "A3mal Dashboard API")
                    .WithPreferredScheme("Bearer") // Forces Bearer auth by default
                    .WithTheme(ScalarTheme.DeepSpace) // Replaces your custom dark CSS with native dark mode
                    .WithDownloadButton(true);
            });

            return app;
        }


        /*
        public static WebApplication UseFirbase(this WebApplication app)
        {
            FirebaseApp.Create(new AppOptions()
            {
                Credential = GoogleCredential.FromFile("firebase-adminsdk.json"),
            });



            return app;
        }*/

    }
}
