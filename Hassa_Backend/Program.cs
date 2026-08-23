using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Microsoft.AspNetCore.HttpOverrides;
using System.Text.Json.Serialization;
using Hassa_Backend.Models.Entities.UserManagment;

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
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Clear default loopback network restrictions so it trusts your tunnel proxy
    options.KnownProxies.Clear();
    options.KnownNetworks.Clear();
});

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


await app.UseIdentitySeedRoles(Roles.SuperAdmin, Roles.Admin, Roles.User, Roles.Customer);
app.UseAuth();
//await app.UseSeeder();
//await app.UseDomainSeeder();
//await app.UseSeedRolePermissions(Roles.SuperAdmin);
/*
// Seeders query the current EF model, so local/test databases must be migrated first.
// Production migrations remain part of the deployment workflow.
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
    await app.UseDatabaseMigrations();

// Small, deterministic fixture set used only by the isolated Playwright suite.
if (app.Environment.IsEnvironment("Testing"))
    await app.UseE2eDataSeeder();

// Demo catalog, customers, orders and payments - local development only.
if (app.Environment.IsDevelopment())
    await app.UseDemoDataSeeder();
*/

app.UseCustomScalar();

app.Use(async (context, next) =>
{
    Console.WriteLine($"Request Path: {context.Request.Path}");
    await next();
    Console.WriteLine($"Response Content-Type: {context.Response.ContentType}");
});

app.MapControllers();

app.MapFallbackToFile("index.html");

app.Run();
