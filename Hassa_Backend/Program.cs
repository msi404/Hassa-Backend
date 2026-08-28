using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Microsoft.AspNetCore.HttpOverrides;
using System.Text.Json.Serialization;
using Hassa_Backend.Models.Entities.UserManagment;

// DOTNET_ENVIRONMENT has host-level precedence when both variables are present. This matters for
// test runners because launchSettings.json can otherwise contribute ASPNETCORE_ENVIRONMENT=Development.
var startupEnvironment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
    ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
if (!string.Equals(startupEnvironment, "Testing", StringComparison.OrdinalIgnoreCase))
{
    EnvFileLoader.LoadFirstAvailable(
        Path.Combine(Directory.GetCurrentDirectory(), ".env"),
        Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".env")));
}

var builder = WebApplication.CreateBuilder(args);

ConfigProvider.config = builder.Configuration;

builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
builder.Services.AddSizeLimit();
builder.Services.AddDbConnection();
AppServicesExtensions.AddCors(builder.Services);
builder.Services.AddIdentityConfig();
builder.Services.AddAuthConfig();
builder.Services.CentralizeAPiRespose();
builder.Services.AddServices(builder.Environment);
// 1. Configure Forwarded Headers
/*
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Clear default loopback network restrictions so it trusts your tunnel proxy
    options.KnownProxies.Clear();
    options.KnownNetworks.Clear();
});*/

builder.Services.AddScalarOpenApiConfig();
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});
var app = builder.Build();

CurrentUser.Configure(app.Services.GetRequiredService<IHttpContextAccessor>());

app.UseForwardedHeaders();
app.UseExceptionHandler();

app.UseHsts();
app.UseHttpsRedirection();
app.UseSecurityHeaders();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("AllowAll");


//await app.UseIdentitySeedRoles(Roles.SuperAdmin, Roles.Admin, Roles.User, Roles.Customer);
app.UseAuth();
//await app.UseSeeder();
//await app.UseDomainSeeder();
//await app.UseSeedRolePermissions(Roles.SuperAdmin);
// Small, deterministic fixture set used only by the isolated Playwright suite.
if (app.Environment.IsEnvironment("Testing"))
{
    await app.UseE2eDataSeeder();
    await app.UseSeedRolePermissions(Roles.Admin);
}

app.UseCustomScalar();

app.MapControllers();

app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
