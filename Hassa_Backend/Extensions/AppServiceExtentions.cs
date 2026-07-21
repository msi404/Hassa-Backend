using FluentValidation;
using FluentValidation.AspNetCore;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Data;
using Hassa_Backend.ExceptionHandlers;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Payments.QiCard;
using Hassa_Backend.Models.Payments.ZainCash;
using Hassa_Backend.Models.Nojoom;
using Hassa_Backend.Models.Sms;
using Hassa_Backend.Models.Whatsapp;
using Hassa_Backend.Services.Payments;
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
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Extensions;

public static class AppServicesExtensions
{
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

    public static IServiceCollection AddDbConnection(this IServiceCollection services)
    {
        var connectionString = ConfigProvider.config.GetConnectionString("DefaultConnection");

        services.AddDbContext<AppData>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        return services;
    }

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

    public static IServiceCollection AddScalarOpenApiConfig(this IServiceCollection services)
    {
        services.AddOpenApi("app", options =>
        {
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Hassa App API",
                    Version = "v1",
                    Description = "Endpoints for the Hassa mobile app."
                };
                return Task.CompletedTask;
            });

            options.ShouldInclude = (apiDesc) => IsInGroup(apiDesc, "app");
        });

        services.AddOpenApi("dashboard", options =>
        {
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Hassa Dashboard API",
                    Version = "v1",
                    Description = "Endpoints used by the admin dashboard."
                };
                return Task.CompletedTask;
            });

            options.ShouldInclude = (apiDesc) => IsInGroup(apiDesc, "dashboard");
        });

        return services;
    }

    private static bool IsInGroup(Microsoft.AspNetCore.Mvc.ApiExplorer.ApiDescription apiDesc, string targetGroup)
    {
        if (apiDesc.ActionDescriptor is not Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor controllerActionDescriptor)
            return false;

        var groupAttr = controllerActionDescriptor.MethodInfo
            .GetCustomAttributes(typeof(SwaggerGroupAttribute), false)
            .Cast<SwaggerGroupAttribute>()
            .FirstOrDefault();

        if (groupAttr == null)
        {
            groupAttr = controllerActionDescriptor.ControllerTypeInfo
                .GetCustomAttributes(typeof(SwaggerGroupAttribute), false)
                .Cast<SwaggerGroupAttribute>()
                .FirstOrDefault();
        }

        if (groupAttr == null) return true;

        return groupAttr.GroupNames.Contains(targetGroup.ToLower());
    }

    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<IPlatformRepository, PlatformRepository>();
        services.AddScoped<ICardsRegionRepository, CardsRegionRepository>();
        services.AddScoped<IPricingRepository, PricingRepository>();
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderItemRepository, OrderItemRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IProvinceRepository, ProvinceRepository>();
        services.AddScoped<IRegionRepository, RegionRepository>();
        services.AddScoped<IClientAddressRepository, ClientAddressRepository>();

        services.AddScoped(provider => new Lazy<IProductRepository>(provider.GetRequiredService<IProductRepository>));
        services.AddScoped(provider => new Lazy<IBrandRepository>(provider.GetRequiredService<IBrandRepository>));
        services.AddScoped(provider => new Lazy<IPlatformRepository>(provider.GetRequiredService<IPlatformRepository>));
        services.AddScoped(provider => new Lazy<ICardsRegionRepository>(provider.GetRequiredService<ICardsRegionRepository>));
        services.AddScoped(provider => new Lazy<IPricingRepository>(provider.GetRequiredService<IPricingRepository>));
        services.AddScoped(provider => new Lazy<IPromotionRepository>(provider.GetRequiredService<IPromotionRepository>));
        services.AddScoped(provider => new Lazy<IOrderRepository>(provider.GetRequiredService<IOrderRepository>));
        services.AddScoped(provider => new Lazy<IOrderItemRepository>(provider.GetRequiredService<IOrderItemRepository>));
        services.AddScoped(provider => new Lazy<IPaymentRepository>(provider.GetRequiredService<IPaymentRepository>));
        services.AddScoped(provider => new Lazy<IDeliveryRepository>(provider.GetRequiredService<IDeliveryRepository>));
        services.AddScoped(provider => new Lazy<IProvinceRepository>(provider.GetRequiredService<IProvinceRepository>));
        services.AddScoped(provider => new Lazy<IRegionRepository>(provider.GetRequiredService<IRegionRepository>));
        services.AddScoped(provider => new Lazy<IClientAddressRepository>(provider.GetRequiredService<IClientAddressRepository>));

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<ICardsRegionService, CardsRegionService>();
        services.AddScoped<IPricingService, PricingService>();
        services.AddScoped<IPromotionService, PromotionService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IOrderItemService, OrderItemService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IDeliveryService, DeliveryService>();
        services.AddScoped<IProvinceService, ProvinceService>();
        services.AddScoped<IRegionService, RegionService>();
        services.AddScoped<IClientAddressService, ClientAddressService>();

        services.AddScoped(provider => new Lazy<IProductService>(provider.GetRequiredService<IProductService>));
        services.AddScoped(provider => new Lazy<IBrandService>(provider.GetRequiredService<IBrandService>));
        services.AddScoped(provider => new Lazy<IPlatformService>(provider.GetRequiredService<IPlatformService>));
        services.AddScoped(provider => new Lazy<ICardsRegionService>(provider.GetRequiredService<ICardsRegionService>));
        services.AddScoped(provider => new Lazy<IPricingService>(provider.GetRequiredService<IPricingService>));
        services.AddScoped(provider => new Lazy<IPromotionService>(provider.GetRequiredService<IPromotionService>));
        services.AddScoped(provider => new Lazy<IOrderService>(provider.GetRequiredService<IOrderService>));
        services.AddScoped(provider => new Lazy<IOrderItemService>(provider.GetRequiredService<IOrderItemService>));
        services.AddScoped(provider => new Lazy<IPaymentService>(provider.GetRequiredService<IPaymentService>));
        services.AddScoped(provider => new Lazy<IDeliveryService>(provider.GetRequiredService<IDeliveryService>));
        services.AddScoped(provider => new Lazy<IProvinceService>(provider.GetRequiredService<IProvinceService>));
        services.AddScoped(provider => new Lazy<IRegionService>(provider.GetRequiredService<IRegionService>));
        services.AddScoped(provider => new Lazy<IClientAddressService>(provider.GetRequiredService<IClientAddressService>));

        services.AddScoped<IServiceManger, ServiceManger>();

        services.AddScoped<IFileStorageService, FileStorageService>();

        services.AddScoped<DynamicAuthActionFilter>();

        services.AddValidatorsFromAssembly(typeof(AppServicesExtensions).Assembly);
        services.AddFluentValidationAutoValidation();

        services.AddExceptionHandler<ValidationExceptionHandler>();
        services.AddProblemDetails();

        TypeAdapterConfig.GlobalSettings.Default.PreserveReference(true);
        services.AddMapster();

        services.Configure<WhatsAppOptions>(ConfigProvider.config.GetSection("WhatsApp"));

        services.Configure<SmsOptions>(ConfigProvider.config.GetSection("Sms"));

        services.Configure<NojoomOptions>(ConfigProvider.config.GetSection("Nojoom"));

        services.AddHttpClient<ISmsService, SmsService>();

        services.AddHttpClient<IWhatsAppService, WhatsAppService>();

        services.Configure<ZainCashOptions>(ConfigProvider.config.GetSection("ZainCash"));
        services.Configure<QiCardOptions>(ConfigProvider.config.GetSection("QiCard"));

        services.AddHttpClient<ZainCashGateway>();
        services.AddHttpClient<QiCardGateway>();

        services.AddScoped<IPaymentGateway>(provider => provider.GetRequiredService<ZainCashGateway>());
        services.AddScoped<IPaymentGateway>(provider => provider.GetRequiredService<QiCardGateway>());

        services.AddScoped<IPaymentGatewayFactory, PaymentGatewayFactory>();
        services.AddScoped<IPaymentGatewayService, PaymentGatewayService>();
        services.AddHttpClient<INojoomService, NojoomService>();

        services.AddScoped<INojoomFulfillmentService, NojoomFulfillmentService>();

        services.AddScoped<IOTPServices, OTPService>();
        services.AddScoped<IAuthServices, AuthService>();
        services.AddScoped<IRolePermissionService, RolePermissionService>();

        return services;
    }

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

                var response = BaseResponse<object>.Fail(
                    string.Join("; ", errors),
                    stateCode: StatusCodes.Status400BadRequest
                );

                return new BadRequestObjectResult(response);
            };
        });

        return services;
    }

    public static IServiceCollection AddSizeLimit(this IServiceCollection services)
    {
        services.Configure<KestrelServerOptions>(options =>
        {
            options.Limits.MaxRequestBodySize = 10 * 1024 * 5 * 100;
        });

        return services;
    }
}
