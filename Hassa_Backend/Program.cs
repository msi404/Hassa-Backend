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
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles)
    .AddMvcOptions(options => options.Conventions.Add(new VersionedRouteConvention()));
builder.Services.AddApiVersioningConfig();
builder.Services.AddSizeLimit();
builder.Services.AddDbConnection();
AppServicesExtensions.AddCors(builder.Services);
builder.Services.AddIdentityConfig();
builder.Services.AddAuthConfig();
builder.Services.CentralizeAPiRespose();
builder.Services.AddServices(builder.Environment);
// 1. Configure Forwarded Headers
// The app runs behind a TLS-terminating reverse proxy that forwards cleartext HTTP
// with X-Forwarded-Proto: https. Without honoring that header, Request.IsHttps stays
// false for every request, which silently disables UseHsts() (the Strict-Transport-Security
// header is never emitted) and UseHttpsRedirection() (no redirect is issued).
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // The container port is only reachable through the proxy, so trust the forwarded
    // headers regardless of the immediate peer address.
    options.KnownProxies.Clear();
    options.KnownNetworks.Clear();
});

builder.Services.AddScalarOpenApiConfig();
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});
// Kestrel listens on HTTP only (TLS terminates at the proxy), so UseHttpsRedirection
// cannot infer a target port. Pin it to the public HTTPS port explicitly.
builder.Services.AddHttpsRedirection(options => options.HttpsPort = 443);
var app = builder.Build();

CurrentUser.Configure(app.Services.GetRequiredService<IHttpContextAccessor>());

app.UseForwardedHeaders();
app.UseExceptionHandler();

app.UseHsts();
app.UseHttpsRedirection();
app.UseSecurityHeaders();
app.UseStaticFiles();
// Transitional: map pre-versioning /api/* URLs onto /api/v1/*. Must run before routing.
app.UseLegacyApiVersionRewrite();
app.UseRouting();
app.UseCors("AllowAll");


//await app.UseIdentitySeedRoles(Roles.SuperAdmin, Roles.Admin, Roles.User, Roles.Customer);
app.UseAuth();

// After UseAuth so context.User is populated - the middleware only logs authenticated requests.
app.UseUserActivityLogging();
//await app.UseSeeder();
//await app.UseDomainSeeder();
//await app.UseSeedRolePermissions(Roles.SuperAdmin);
// Small, deterministic fixture set used only by the isolated Playwright suite.
if (app.Environment.IsEnvironment("Testing"))
{
    await app.UseE2eDataSeeder();
    await app.UseSeedRolePermissions(Roles.Admin);
    await app.UseSeedSelectedRolePermissions(Roles.User,
    [
        ("Bein", "GetProvinces"),
        ("Bein", "Activate"),
        ("Cart", "Get"),
        ("Cart", "AddItem"),
        ("Cart", "AddOffer"),
        ("Cart", "UpdateItem"),
        ("Cart", "RemoveItem"),
        ("Cart", "Clear"),
        ("Checkout", "SaveDeliveryInformation"),
        ("Checkout", "Checkout"),
        ("Checkout", "InstantCheckout"),
        ("Checkout", "Confirm"),
        ("Checkout", "PreviewPromotion"),
        ("ClientAddresses", "CreateMyAddress"),
        ("ClientAddresses", "GetMyAddresses"),
        ("Orders", "GetMyOrders"),
        ("Orders", "GetMyOrder"),
        ("Orders", "RevealCard"),
        ("PaymentGateway", "Initiate"),
        ("PaymentGateway", "Verify"),
        ("Profile", "Get"),
        ("Profile", "Update"),
        ("Profile", "UpdatePhoto"),
        ("UserPaymentMethods", "GetMine"),
        ("UserPaymentMethods", "Tokenize"),
        ("UserPaymentMethods", "GetStatus"),
        ("UserPaymentMethods", "Verify"),
        ("UserPaymentMethods", "SetDefault"),
        ("UserPaymentMethods", "Delete")
    ]);
}

app.UseCustomScalar();

app.MapControllers();

app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
