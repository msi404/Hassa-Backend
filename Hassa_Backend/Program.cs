using Hassa_Backend.Data;
using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
ConfigProvider.config = builder.Configuration;

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSizeLimit();
builder.Services.AddDbConnection();
AppServicesExtensions.AddCors(builder.Services);
builder.Services.AddIdentityConfig();
builder.Services.AddAuthConfig();
builder.Services.AddScalarOpenApiConfig();
builder.Services.CentralizeAPiRespose();
builder.Services.AddServices();

builder.Services.AddDbContext<AppData>(options =>
{
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"));
});
/*
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.ListenAnyIP(80);
});*/

var app = builder.Build();


app.UseHsts();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("AllowAll");
await app.UseIdentitySeedRoles(Roles.SuperAdmin, Roles.Admin, Roles.User);
app.UseAuth();
app.UseFirbase();
await app.UseSeeder();


app.UseCustomScalar();
//app.UseContentSecurityPolicy();

app.Use(async (context, next) =>
{
    Console.WriteLine($"Request Path: {context.Request.Path}");
    await next();
    Console.WriteLine($"Response Content-Type: {context.Response.ContentType}");
});

app.MapControllers();



// edit from github codespaces
app.MapFallbackToFile("index.html");


app.Run();