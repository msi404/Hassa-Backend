using Hassa_Backend.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hassa_Backend.Data;

// EF tools use this factory without executing Program.cs or initializing authentication.
public sealed class AppDataFactory : IDesignTimeDbContextFactory<AppData>
{
    public AppData CreateDbContext(string[] args)
    {
        var currentDirectory = Directory.GetCurrentDirectory();
        var projectDirectory = File.Exists(Path.Combine(currentDirectory, "Hassa_Backend.csproj"))
            ? currentDirectory
            : Directory.Exists(Path.Combine(currentDirectory, "Hassa_Backend"))
                ? Path.Combine(currentDirectory, "Hassa_Backend")
                : AppContext.BaseDirectory;

        var startupEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        if (!string.Equals(startupEnvironment, "Testing", StringComparison.OrdinalIgnoreCase))
        {
            EnvFileLoader.LoadFirstAvailable(
                Path.Combine(projectDirectory, ".env"),
                Path.GetFullPath(Path.Combine(projectDirectory, "..", ".env")));
        }

        // Use the application's standard JSON, user-secrets, environment and argument providers.
        // Creating the builder alone does not register the application's services or start a host.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(AppData).Assembly.GetName().Name,
            ContentRootPath = projectDirectory
        });

        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection must be supplied through deployment secrets or an environment variable.");

        var options = new DbContextOptionsBuilder<AppData>()
            .UseNpgsql(connectionString)
            .Options;

        return new AppData(options);
    }
}
