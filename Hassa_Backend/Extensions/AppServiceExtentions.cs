using Hassa_Backend.ActionFilters;
using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Sms;
using Hassa_Backend.Models.Whatsapp;
using Hassa_Backend.Repositories;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Auth;
using Mapster;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Repositories;
using Mapster;
using Hassa_Backend.Models.Entities.UserManagment;

namespace Hassa_Backend.Extensions;

public static class AppServicesExtensions
{
    // ----------------------------
    // IDENTITY CONFIG
    // ----------------------------
    public static IServiceCollection AddIdentityConfig(this IServiceCollection services)
    {
        services.AddIdentity<User, ApplicationRole>(options =>
        {
            options.Password.RequireDigit = false;

            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 6;
        })
        .AddEntityFrameworkStores<AppData>()
        .AddDefaultTokenProviders();

        services.AddMemoryCache();
        services.AddSession();

        return services;
    }

    // ----------------------------
    // DATABASE CONFIG
    // ----------------------------
    public static IServiceCollection AddDbConnection(this IServiceCollection services)
    {
        var connectionString = ConfigProvider.config.GetConnectionString("C_str");

        services.AddDbContext<AppData>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        return services;
    }

    // ----------------------------
    // CORS CONFIG
    // ----------------------------
    public static IServiceCollection AddCors(this IServiceCollection services)
    {
        services.AddCors(options =>
        {
            options.AddPolicy("AllowAll", policy =>
            {
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader();
            });
        });

        return services;
    }

    // ----------------------------
    // AUTHENTICATION / JWT CONFIG
    // ----------------------------
    public static IServiceCollection AddAuthConfig(this IServiceCollection services)
    {
        string jwtSignInKey = ConfigProvider.config.GetSection("Jwt:SecretKey").Get<string>();

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "plus.a3mal.com",
                ValidateAudience = false,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSignInKey))
            };
        });

        services.AddAuthorization();

        return services;
    }

    // ----------------------------
    // Scalar CONFIG (.NET 10 / SWASHBUCKLE 7)
    // ----------------------------
    public static IServiceCollection AddScalarOpenApiConfig(this IServiceCollection services)
    {
        // 1. Register the "app" document
        services.AddOpenApi("app", options =>
        {
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "A3mal App API",
                    Version = "v1",
                    Description = "Endpoints for the A3mal mobile app."
                };
                return Task.CompletedTask;
            });

            // Replaces Swagger DocInclusionPredicate for the App document
            options.ShouldInclude = (apiDesc) => IsInGroup(apiDesc, "app");
        });

        // 2. Register the "dashboard" document
        services.AddOpenApi("dashboard", options =>
        {
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "A3mal Dashboard API",
                    Version = "v1",
                    Description = "Endpoints used by the admin dashboard."
                };
                return Task.CompletedTask;
            });

            // Replaces Swagger DocInclusionPredicate for the Dashboard document
            options.ShouldInclude = (apiDesc) => IsInGroup(apiDesc, "dashboard");
        });

        return services;
    }

    // Helper method replacing your custom inclusion logic
    private static bool IsInGroup(Microsoft.AspNetCore.Mvc.ApiExplorer.ApiDescription apiDesc, string targetGroup)
    {
        if (apiDesc.ActionDescriptor is not Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor controllerActionDescriptor)
            return false;

        // Try action-level attribute
        var groupAttr = controllerActionDescriptor.MethodInfo
            .GetCustomAttributes(typeof(SwaggerGroupAttribute), false)
            .Cast<SwaggerGroupAttribute>()
            .FirstOrDefault();

        if (groupAttr == null)
        {
            // Try class-level attribute
            groupAttr = controllerActionDescriptor.ControllerTypeInfo
                .GetCustomAttributes(typeof(SwaggerGroupAttribute), false)
                .Cast<SwaggerGroupAttribute>()
                .FirstOrDefault();
        }

        // If no attribute found, include in everything by default
        if (groupAttr == null) return true;

        return groupAttr.GroupNames.Contains(targetGroup.ToLower());
    }

    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IRepositoryManger, RepositoryManager>();
        services.AddScoped<IOrderService, OrderServices>();
        services.AddScoped<IServiceManger, ServiceManger>();
        services.AddMapster();

        services.Configure<WhatsAppOptions>(ConfigProvider.config.GetSection("WhatsApp"));

        services.Configure<SmsOptions>(ConfigProvider.config.GetSection("Sms"));

        services.AddHttpClient<ISmsService, SmsService>();

        services.AddHttpClient<IWhatsAppService, WhatsAppService>();

        services.AddScoped<IOTPServices, OTPService>();
        services.AddScoped<IAuthServices, AuthService>();
        services.AddScoped<IRolePermissionService, RolePermissionService>();

        return services;
    }

    // ----------------------------
    // CENTRALIZED API RESPONSE
    // ----------------------------
    public static IServiceCollection CentralizeAPiRespose(this IServiceCollection services)
    {
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();

                var response = ApiResponse<object>.Fail(
                    string.Join("; ", errors),
                    statusCode: StatusCodes.Status400BadRequest
                );

                return new BadRequestObjectResult(response);
            };
        });

        return services;
    }

    // ----------------------------
    // REQUEST SIZE LIMIT
    // ----------------------------
    public static IServiceCollection AddSizeLimit(this IServiceCollection services)
    {
        services.Configure<KestrelServerOptions>(options =>
        {
            options.Limits.MaxRequestBodySize = 10 * 1024 * 5 * 100;
        });

        return services;
    }
}
