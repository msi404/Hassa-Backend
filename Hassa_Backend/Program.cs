using System.Text.Json.Serialization;
using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Entities.UserManagment;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

ConfigProvider.config = builder.Configuration;

builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
builder.Services.AddSizeLimit();
builder.Services.AddDbConnection();
AppServicesExtensions.AddCors(builder.Services);
builder.Services.AddIdentityConfig();
builder.Services.AddAuthConfig();
builder.Services.AddScalarOpenApiConfig();
builder.Services.CentralizeAPiRespose();
builder.Services.AddServices();

var app = builder.Build();

app.UseExceptionHandler();

app.UseHsts();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("AllowAll");
await app.UseIdentitySeedRoles(Roles.SuperAdmin, Roles.Admin, Roles.User);
app.UseAuth();
await app.UseSeeder();
await app.UseDomainSeeder();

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
