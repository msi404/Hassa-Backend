using System.Text.Json;
using System.Text.Json.Serialization;
using Hassa_Backend.Controllers;
using Hassa_Backend.Extensions;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

// Build only MVC and OpenAPI metadata: no database, application services, seeders or payment jobs.
// Run from the repository root: dotnet run --project tools/OpenApiExport
var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Hassa_Backend", "Hassa_Backend.csproj")))
    directory = directory.Parent;
var root = directory?.FullName ?? throw new InvalidOperationException("Run the exporter inside the backend repository.");
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    ApplicationName = typeof(DashboardController).Assembly.GetName().Name,
    ContentRootPath = Path.Combine(root, "Hassa_Backend"),
    EnvironmentName = "OpenApiExport"
});
builder.Logging.ClearProviders();
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Services.AddControllersWithViews()
    .AddApplicationPart(typeof(DashboardController).Assembly)
    .AddJsonOptions(options => options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles)
    .AddMvcOptions(options => options.Conventions.Add(new VersionedRouteConvention()));
builder.Services.AddApiVersioningConfig();
builder.Services.AddScalarOpenApiConfig();
await using var app = builder.Build();
app.MapControllers();
app.MapOpenApi();
await app.StartAsync();
try
{
    var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    using var client = new HttpClient { BaseAddress = new Uri(address) };
    var json = await client.GetStringAsync("/openapi/dashboard.json");
    using var document = JsonDocument.Parse(json);
    if (!document.RootElement.GetProperty("paths").TryGetProperty("/api/v1/dashboard/summary", out _))
        throw new InvalidOperationException("Dashboard summary is missing from the generated document.");
    using var appDocument = JsonDocument.Parse(await client.GetStringAsync("/openapi/app.json"));
    if (appDocument.RootElement.GetProperty("paths").TryGetProperty("/api/v1/dashboard/summary", out _))
        throw new InvalidOperationException("Dashboard summary must not appear in the app document.");
    const string revealPath = "/api/v1/dashboard/orders/{orderId}/serials/reveal";
    if (!document.RootElement.GetProperty("paths").TryGetProperty(revealPath, out _)
        || appDocument.RootElement.GetProperty("paths").TryGetProperty(revealPath, out _))
        throw new InvalidOperationException("Dashboard serial reveal must appear only in the dashboard document.");
    var output = Path.Combine(root, "src", "dev", "api.json");
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    await File.WriteAllTextAsync(output, JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true }) + "\n");
    Console.WriteLine($"Exported dashboard OpenAPI to {output}");
}
finally
{
    await app.StopAsync();
}
