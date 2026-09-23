using FluentValidation;
using FluentValidation.AspNetCore;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Data;
using Hassa_Backend.ExceptionHandlers;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Cards;
using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.QiCard;
using Hassa_Backend.Models.Payments.Tabadul;
using Hassa_Backend.Models.Payments.ZainCash;
using Hassa_Backend.Models.Sms;
using Hassa_Backend.Models.Whatsapp;
using Hassa_Backend.Models.Boxy;
using Hassa_Backend.Models.ActivityLogging;
using Hassa_Backend.Services.ActivityLogging;
using Hassa_Backend.Services.BackgroundJobs;
using Hassa_Backend.Services.Catalog;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.LikeCard;
using Hassa_Backend.Services.BeinConnect;
using Hassa_Backend.Services.Payments;
using Hassa_Backend.Repositories;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Auth;
using Hassa_Backend.Services.Attachment;
using Mapster;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Extensions;

public static class AppServicesExtensions
{
    public static IServiceCollection AddIdentityConfig(this IServiceCollection services)
    {
        services.AddIdentity<User, ApplicationRole>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequiredLength = 10;
            options.Password.RequiredUniqueChars = 4;

            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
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
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection must be supplied through deployment secrets or an environment variable.");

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

            // H-47: the dashboard's refresh token now travels as an HttpOnly cookie instead of a
            // JS-readable value, which requires the browser to send credentials on cross-origin
            // requests. AllowAnyOrigin() (above) is incompatible with AllowCredentials() by spec,
            // so AuthController opts out of "AllowAll" via [EnableCors] and uses this explicit
            // origin allowlist instead. Cors:DashboardOrigins MUST be set to the real dashboard
            // origin(s) (scheme + host + port, e.g. "https://dashboard.hassa.net") before this
            // works - an empty list allows no origin at all, which fails closed.
            // A browser's Origin header never has a trailing slash or path (it's always exactly
            // scheme://host[:port]), but WithOrigins() does an exact string match - a
            // misconfigured value with a trailing slash (an easy copy-paste mistake) would
            // otherwise silently reject every real request and look like a CORS bug.
            var dashboardOrigins = (ConfigProvider.config
                .GetSection("Cors:DashboardOrigins")
                .Get<string[]>() ?? [])
                .Select(origin => origin.TrimEnd('/'))
                .ToArray();

            options.AddPolicy("DashboardAuth", policy =>
            {
                policy.WithOrigins(dashboardOrigins)
                      .AllowAnyMethod()
                      .AllowAnyHeader()
                      .AllowCredentials();
            });

            // M-17: same idea for the store's customer auth (CustomerAuthController) - the web
            // store's refresh token travels as an HttpOnly cookie, so the store origin(s) need a
            // credentialed allowlist (Cors:StoreOrigins, e.g. "https://store-prod.hassa.net").
            // Unlike the dashboard this does NOT fail closed when unset: the mobile app and the
            // store share this controller, so an empty list keeps the old AllowAll behavior (no
            // credentials, refresh token stays in the JSON body) instead of locking out the store.
            var storeOrigins = (ConfigProvider.config
                .GetSection("Cors:StoreOrigins")
                .Get<string[]>() ?? [])
                .Select(origin => origin.TrimEnd('/'))
                .ToArray();

            options.AddPolicy("StoreAuth", policy =>
            {
                if (storeOrigins.Length == 0)
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyMethod()
                          .AllowAnyHeader();
                    return;
                }

                policy.WithOrigins(storeOrigins)
                      .AllowAnyMethod()
                      .AllowAnyHeader()
                      .AllowCredentials();
            });
        });

        return services;
    }

    public static IServiceCollection AddAuthConfig(this IServiceCollection services)
    {
        var jwtSignInKey = ConfigProvider.config["Jwt:SecretKey"];
        if (string.IsNullOrWhiteSpace(jwtSignInKey) || Encoding.UTF8.GetByteCount(jwtSignInKey) < 32)
            throw new InvalidOperationException(
                "Jwt:SecretKey must be supplied through deployment secrets and contain at least 32 bytes.");

        // M-35: tokens must be minted for this API specifically, so a token issued by another
        // service that happens to share the signing key and issuer is rejected.
        var jwtAudience = ConfigProvider.config["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(jwtAudience))
            throw new InvalidOperationException("Jwt:Audience must be configured.");

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = "store.hassa.net",
                ValidateAudience = true,
                ValidAudience = jwtAudience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSignInKey))
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (!Guid.TryParse(userId, out var parsedUserId))
                    {
                        context.Fail("The access token does not contain a valid user identifier.");
                        return;
                    }

                    var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<User>>();
                    var user = await userManager.FindByIdAsync(parsedUserId.ToString());
                    if (user is null)
                    {
                        context.Fail("The user for this access token no longer exists.");
                        return;
                    }

                    // Roles are security state, not immutable token data. Reject a token whose role
                    // claim no longer matches the account so role removal takes effect immediately.
                    var claimedRoles = context.Principal?.FindAll(ClaimTypes.Role)
                        .Select(claim => claim.Value)
                        .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
                    var currentRoles = (await userManager.GetRolesAsync(user))
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (claimedRoles.Count == 0 || !claimedRoles.IsSubsetOf(currentRoles))
                        context.Fail("The roles in this access token are no longer valid.");
                },
                OnChallenge = context =>
                {
                    // A JWT can remain cryptographically valid after its account has
                    // been deleted or the application switches databases. Return a
                    // controlled 401 rather than allowing a later FK failure to leak
                    // out as a 500 while creating user-owned records.
                    context.HandleResponse();
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return context.Response.WriteAsJsonAsync(
                        BaseResponse<object>.Fail("Your session is no longer valid. Please sign in again.", StatusCodes.Status401Unauthorized),
                        context.HttpContext.RequestAborted);
                }
            };
        });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        var authenticationPermitLimit = ConfigProvider.config
            .GetValue<int?>("RateLimiting:AuthenticationPermitLimit") ?? 10;
        var promotionPermitLimit = ConfigProvider.config
            .GetValue<int?>("RateLimiting:PromotionPermitLimit") ?? 20;

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("authentication", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = authenticationPermitLimit,
                        Window = TimeSpan.FromMinutes(5),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            // Bounds how many promo codes a single caller can try against the (now message-
            // generic) preview/checkout evaluation, since even a uniform rejection message still
            // lets a very high-volume guesser eventually confirm a code via the one signal that
            // can't be hidden - success (M-21). Partitioned by user id, falling back to IP for the
            // rare unauthenticated case, so rotating IPs on one account doesn't reset the budget.
            options.AddPolicy("promotion", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                        ?? httpContext.Connection.RemoteIpAddress?.ToString()
                        ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = promotionPermitLimit,
                        Window = TimeSpan.FromMinutes(5),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
        });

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

                document.Servers = new List<OpenApiServer>
                {
                    new OpenApiServer
                    {
                        // Keep Scalar requests on the current origin, including tunnel hosts.
                        Url = "/"
                    }
                };
                return Task.CompletedTask;
            });

            options.AddDocumentTransformer(AddBearerScheme);
            options.AddSchemaTransformer(DescribeEnums);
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
                document.Servers = new List<OpenApiServer>
                {
                    new OpenApiServer
                    {
                        // Keep Scalar requests on the current origin, including tunnel hosts.
                        Url = "/"
                    }
                };
                return Task.CompletedTask;
            });

            options.AddDocumentTransformer(AddBearerScheme);
            options.AddSchemaTransformer(DescribeEnums);
            options.ShouldInclude = (apiDesc) => IsInGroup(apiDesc, "dashboard");
        });

        return services;
    }

    private static Task AddBearerScheme(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        var scheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Name = "Authorization",
            Description = "Paste your JWT access token (without the \"Bearer \" prefix)."
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = scheme;

        document.Security ??= new List<OpenApiSecurityRequirement>();
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
        });

        return Task.CompletedTask;
    }

    private static Task DescribeEnums(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        var type = context.JsonTypeInfo.Type;
        var enumType = Nullable.GetUnderlyingType(type) ?? type;

        if (!enumType.IsEnum)
            return Task.CompletedTask;

        var legend = string.Join(
            "\n",
            Enum.GetNames(enumType).Select(name =>
            {
                var value = Convert.ToInt64(Enum.Parse(enumType, name));
                return $"- `{value}` — {name}";
            }));

        var heading = $"**{enumType.Name} values:**";
        schema.Description = string.IsNullOrWhiteSpace(schema.Description)
            ? $"{heading}\n\n{legend}"
            : $"{schema.Description}\n\n{heading}\n\n{legend}";

        return Task.CompletedTask;
    }

    private static readonly string[] WriteHttpMethods = ["POST", "PUT", "PATCH", "DELETE"];

    private static bool IsInGroup(Microsoft.AspNetCore.Mvc.ApiExplorer.ApiDescription apiDesc, string targetGroup)
    {
        if (apiDesc.ActionDescriptor is not Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor controllerActionDescriptor)
            return false;

        var target = targetGroup.ToLower();

        // A group declared on the action itself is the most specific and always wins.
        var methodAttr = controllerActionDescriptor.MethodInfo
            .GetCustomAttributes(typeof(SwaggerGroupAttribute), false)
            .Cast<SwaggerGroupAttribute>()
            .FirstOrDefault();

        if (methodAttr != null)
            return methodAttr.GroupNames.Contains(target);

        // Write verbs can be narrowed at the class level, which is the only way to reach the
        // CRUD actions inherited from CrudControllerBase without overriding each one.
        if (WriteHttpMethods.Contains(apiDesc.HttpMethod?.ToUpperInvariant()))
        {
            var writeAttr = controllerActionDescriptor.ControllerTypeInfo
                .GetCustomAttributes(typeof(SwaggerWriteGroupAttribute), false)
                .Cast<SwaggerWriteGroupAttribute>()
                .FirstOrDefault();

            if (writeAttr != null)
                return writeAttr.GroupNames.Contains(target);
        }

        var classAttr = controllerActionDescriptor.ControllerTypeInfo
            .GetCustomAttributes(typeof(SwaggerGroupAttribute), false)
            .Cast<SwaggerGroupAttribute>()
            .FirstOrDefault();

        // No attribute anywhere means "include in every document".
        return classAttr == null || classAttr.GroupNames.Contains(target);
    }

    public static IServiceCollection AddServices(this IServiceCollection services, IHostEnvironment environment)
    {
        var configuredKeyRingPath = ConfigProvider.config["DataProtection:KeyRingPath"];
        if (string.IsNullOrWhiteSpace(configuredKeyRingPath))
            throw new InvalidOperationException("DataProtection:KeyRingPath must be configured.");

        var keyRingPath = Path.IsPathRooted(configuredKeyRingPath)
            ? Path.GetFullPath(configuredKeyRingPath)
            : Path.GetFullPath(configuredKeyRingPath, environment.ContentRootPath);
        Directory.CreateDirectory(keyRingPath);

        var applicationName = ConfigProvider.config["DataProtection:ApplicationName"];
        if (string.IsNullOrWhiteSpace(applicationName))
            applicationName = "Hassa_Backend";

        services.AddDataProtection()
            .SetApplicationName(applicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));

        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderItemRepository, OrderItemRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IPaymentTransactionRepository, PaymentTransactionRepository>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IProvinceRepository, ProvinceRepository>();
        services.AddScoped<IRegionRepository, RegionRepository>();
        services.AddScoped<IClientAddressRepository, ClientAddressRepository>();
        services.AddScoped<IUserPaymentMethodRepository, UserPaymentMethodRepository>();
        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<IBannerRepository, BannerRepository>();
        services.AddScoped<IPlatformRepository, PlatformRepository>();
        services.AddScoped<IPlatformTypeRepository, PlatformTypeRepository>();
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICardIssuanceRepository, CardIssuanceRepository>();
        services.AddScoped<IBeinConnectSubscriptionRepository, BeinConnectSubscriptionRepository>();
        services.AddScoped<IOfferRepository, OfferRepository>();
        services.AddScoped<IOfferItemRepository, OfferItemRepository>();
        services.AddScoped<IBeinConnectSubscriptionRepository, BeinConnectSubscriptionRepository>();

        services.AddScoped(provider => new Lazy<IOrderRepository>(provider.GetRequiredService<IOrderRepository>));
        services.AddScoped(provider => new Lazy<IOrderItemRepository>(provider.GetRequiredService<IOrderItemRepository>));
        services.AddScoped(provider => new Lazy<IPaymentRepository>(provider.GetRequiredService<IPaymentRepository>));
        services.AddScoped(provider => new Lazy<IPaymentTransactionRepository>(provider.GetRequiredService<IPaymentTransactionRepository>));
        services.AddScoped(provider => new Lazy<IDeliveryRepository>(provider.GetRequiredService<IDeliveryRepository>));
        services.AddScoped(provider => new Lazy<IProvinceRepository>(provider.GetRequiredService<IProvinceRepository>));
        services.AddScoped(provider => new Lazy<IRegionRepository>(provider.GetRequiredService<IRegionRepository>));
        services.AddScoped(provider => new Lazy<IClientAddressRepository>(provider.GetRequiredService<IClientAddressRepository>));
        services.AddScoped(provider => new Lazy<IUserPaymentMethodRepository>(provider.GetRequiredService<IUserPaymentMethodRepository>));
        services.AddScoped(provider => new Lazy<IBrandRepository>(provider.GetRequiredService<IBrandRepository>));
        services.AddScoped(provider => new Lazy<IBannerRepository>(provider.GetRequiredService<IBannerRepository>));
        services.AddScoped(provider => new Lazy<IPlatformRepository>(provider.GetRequiredService<IPlatformRepository>));
        services.AddScoped(provider => new Lazy<IPlatformTypeRepository>(provider.GetRequiredService<IPlatformTypeRepository>));
        services.AddScoped(provider => new Lazy<IPromotionRepository>(provider.GetRequiredService<IPromotionRepository>));
        services.AddScoped(provider => new Lazy<IProductRepository>(provider.GetRequiredService<IProductRepository>));
        services.AddScoped(provider => new Lazy<ICardIssuanceRepository>(provider.GetRequiredService<ICardIssuanceRepository>));
        services.AddScoped(provider => new Lazy<IBeinConnectSubscriptionRepository>(provider.GetRequiredService<IBeinConnectSubscriptionRepository>));
        services.AddScoped(provider => new Lazy<IOfferRepository>(provider.GetRequiredService<IOfferRepository>));
        services.AddScoped(provider => new Lazy<IOfferItemRepository>(provider.GetRequiredService<IOfferItemRepository>));
        services.AddScoped(provider => new Lazy<IBeinConnectSubscriptionRepository>(provider.GetRequiredService<IBeinConnectSubscriptionRepository>));

        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IPaymentTransactionService, PaymentTransactionService>();
        services.AddScoped<IDeliveryService, DeliveryService>();
        services.AddScoped<IProvinceService, ProvinceService>();
        services.AddScoped<IRegionService, RegionService>();
        services.AddScoped<IClientAddressService, ClientAddressService>();
        services.AddScoped<IBrandService, BrandService>();
        services.AddScoped<IBannerService, BannerService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<IPlatformTypeService, PlatformTypeService>();
        services.AddScoped<IPromotionService, PromotionService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ISearchService, SearchService>();

        services.AddScoped(provider => new Lazy<IOrderService>(provider.GetRequiredService<IOrderService>));
        services.AddScoped(provider => new Lazy<IPaymentService>(provider.GetRequiredService<IPaymentService>));
        services.AddScoped(provider => new Lazy<IPaymentTransactionService>(provider.GetRequiredService<IPaymentTransactionService>));
        services.AddScoped(provider => new Lazy<IDeliveryService>(provider.GetRequiredService<IDeliveryService>));
        services.AddScoped(provider => new Lazy<IProvinceService>(provider.GetRequiredService<IProvinceService>));
        services.AddScoped(provider => new Lazy<IRegionService>(provider.GetRequiredService<IRegionService>));
        services.AddScoped(provider => new Lazy<IClientAddressService>(provider.GetRequiredService<IClientAddressService>));
        services.AddScoped(provider => new Lazy<IBrandService>(provider.GetRequiredService<IBrandService>));
        services.AddScoped(provider => new Lazy<IBannerService>(provider.GetRequiredService<IBannerService>));
        services.AddScoped(provider => new Lazy<IPlatformService>(provider.GetRequiredService<IPlatformService>));
        services.AddScoped(provider => new Lazy<IPlatformTypeService>(provider.GetRequiredService<IPlatformTypeService>));
        services.AddScoped(provider => new Lazy<IPromotionService>(provider.GetRequiredService<IPromotionService>));
        services.AddScoped(provider => new Lazy<IProductService>(provider.GetRequiredService<IProductService>));

        services.AddHttpContextAccessor();

        services.AddScoped<IServiceManger, ServiceManger>();

        services.AddScoped<ICartService, CartService>();
        services.AddScoped<ICartReservationService, CartReservationService>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<IFulfillmentService, FulfillmentService>();
        services.AddScoped<IBeinConnectService, BeinConnectService>();
        services.AddSingleton<IBeinUnclaimedSubscriptionsCache, BeinUnclaimedSubscriptionsCache>();
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddScoped<BeinPhoneVerificationService>();
        services.AddScoped<IOfferService, OfferService>();

        services.AddScoped<IDeliveryDispatchService, BoxyDeliveryDispatchService>();

        services.AddScoped<DynamicAuthActionFilter>();

        services.AddValidatorsFromAssembly(typeof(AppServicesExtensions).Assembly);
        services.AddFluentValidationAutoValidation();

        services.AddExceptionHandler<ResourceNotFoundExceptionHandler>();
        services.AddExceptionHandler<ValidationExceptionHandler>();
        services.AddExceptionHandler<BadRequestExceptionHandler>();
        services.AddExceptionHandler<CartExceptionHandler>();
        services.AddExceptionHandler<CardsApiExceptionHandler>();
        services.AddExceptionHandler<LikeCardApiExceptionHandler>();
        // Registered last: catches everything the type-specific handlers above did not claim and
        // returns the real error details instead of an empty HTTP 500.
        services.AddExceptionHandler<UnhandledExceptionHandler>();
        services.AddProblemDetails();

        TypeAdapterConfig.GlobalSettings.Default.PreserveReference(true);
        TypeAdapterConfig.GlobalSettings.Default.MaxDepth(2);
        TypeAdapterConfig<Hassa_Backend.Models.Entities.Core.Order, OrderDTO>.NewConfig()
            .Map(destination => destination.PaymentProvider,
                source => source.Payment == null ? (PaymentProvider?)null : source.Payment.Provider);
        TypeAdapterConfig<BeinConnectSubscription, BeinConnectSubscriptionDTO>
            .NewConfig()
            .Map(destination => destination.ClientName, source => source.User.FullName);
        services.AddMapster();

        services.Configure<WhatsAppOptions>(ConfigProvider.config.GetSection("WhatsApp"));

        services.Configure<SmsOptions>(ConfigProvider.config.GetSection("Sms"));

        services.Configure<BoxyOptions>(ConfigProvider.config.GetSection("Boxy"));
        services.Configure<BoxyDeliverySyncOptions>(ConfigProvider.config.GetSection("BoxyDeliverySync"));

        // Config section was renamed "Cards" -> "nojoom"; keep this in sync with appsettings.json.
        services.AddOptions<CardsOptions>()
            .Bind(ConfigProvider.config.GetSection("nojoom"))
            .Validate(
                options => options.RequestTimeoutSeconds is >= 5 and <= 120,
                "nojoom:RequestTimeoutSeconds must be between 5 and 120.")
            .ValidateOnStart();
        services.Configure<LikeCardOptions>(ConfigProvider.config.GetSection("LikeCard"));
        services.Configure<BeinConnectOptions>(ConfigProvider.config.GetSection("BeinConnect"));
        services.PostConfigure<BeinConnectOptions>(options =>
        {
            var environmentBaseUrl = Environment.GetEnvironmentVariable("BEIN_CONNECT_BASE_URL");
            var environmentApiKey = Environment.GetEnvironmentVariable("BEIN_CONNECT_API_KEY");
            if (!string.IsNullOrWhiteSpace(environmentBaseUrl))
                options.BaseUrl = environmentBaseUrl;
            if (!string.IsNullOrWhiteSpace(environmentApiKey))
                options.ApiKey = environmentApiKey;
        });
        services.Configure<ProductSyncOptions>(ConfigProvider.config.GetSection("ProductSync"));

        services.AddHttpClient<ISmsService, SmsService>();

        services.AddHttpClient<IWhatsAppService, WhatsAppService>();

        services.AddHttpClient<IBoxyClient, BoxyClient>((serviceProvider, client) =>
        {
            var boxyOptions = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<BoxyOptions>>().Value;
            if (Uri.TryCreate(boxyOptions.BaseUrl, UriKind.Absolute, out var baseUri))
                client.BaseAddress = baseUri;
            client.Timeout = TimeSpan.FromSeconds(30);
        }).RedactLoggedHeaders(["api-key", "api-secret"]);

        services.AddHttpClient<ICardsService, CardsService>((serviceProvider, client) =>
        {
            var options = serviceProvider
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<CardsOptions>>()
                .Value;
            client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
        });

        services.AddHttpClient<ILikeCardService, LikeCardService>((serviceProvider, client) =>
        {
            var options = serviceProvider
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<LikeCardOptions>>()
                .Value;
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.RequestTimeoutSeconds, 5, 120));
        });

        services.AddHttpClient<IBeinConnectClient, BeinConnectClient>((serviceProvider, client) =>
            {
                var options = serviceProvider
                    .GetRequiredService<Microsoft.Extensions.Options.IOptions<BeinConnectOptions>>()
                    .Value;
                if (Uri.TryCreate(options.BaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri))
                    client.BaseAddress = baseUri;
                client.Timeout = TimeSpan.FromSeconds(15);
            })
            .RedactLoggedHeaders(["X-API-Key"]);

        services.AddScoped<ICatalogProviderClient, NojoomCatalogProvider>();
        services.AddScoped<ICatalogProviderClient, LikeCardCatalogProvider>();
        services.AddScoped<ICatalogProviderFactory, CatalogProviderFactory>();

        services.Configure<QiCardOptions>(ConfigProvider.config.GetSection("QiCard"));
        services.Configure<ZainCashOptions>(ConfigProvider.config.GetSection("ZainCash"));
        services.Configure<TabadulOptions>(ConfigProvider.config.GetSection("Tabadul"));
        services.AddHttpClient<QiCardGateway>();
        services.AddHttpClient<ZainCashGateway>();
        services.AddHttpClient<TabadulGateway>();
        services.AddScoped<IPaymentGateway>(sp => sp.GetRequiredService<QiCardGateway>());
        services.AddScoped<IPaymentGateway>(sp => sp.GetRequiredService<ZainCashGateway>());
        services.AddScoped<IPaymentGateway>(sp => sp.GetRequiredService<TabadulGateway>());
        services.AddScoped<IPaymentGatewayFactory, PaymentGatewayFactory>();
        services.AddScoped<IUserPaymentMethodService, UserPaymentMethodService>();
        services.AddScoped<IPaymentGatewayService, PaymentGatewayService>();
        services.AddScoped<CashCollectionService>();
        services.Configure<PaymentReconciliationOptions>(ConfigProvider.config.GetSection("PaymentReconciliation"));

        // Background polling is enabled by default for deployed environments, but
        // local Development can disable live provider calls.
        var backgroundJobsEnabled =
            ConfigProvider.config.GetValue<bool?>("BackgroundJobs:Enabled") ?? true;
        services.AddOptions<PaymentPaidWebhookOptions>()
            .Bind(ConfigProvider.config.GetSection(PaymentPaidWebhookOptions.SectionName))
            .Validate(o => !o.Enabled || (Uri.TryCreate(o.Url, UriKind.Absolute, out var uri) &&
                uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo)),
                "PaymentPaidWebhook:Url must be an absolute HTTPS URL when enabled.")
            .Validate(o => !o.Enabled || o.SigningSecret.Length >= 32,
                "PaymentPaidWebhook:SigningSecret must contain at least 32 characters when enabled.")
            .Validate(o => o.PollIntervalSeconds is >= 1 and <= 300 &&
                o.TimeoutSeconds is >= 1 and <= 60 && o.BatchSize is >= 1 and <= 100,
                "PaymentPaidWebhook polling, timeout or batch size is outside the supported range.")
            .ValidateOnStart();
        services.AddHttpClient<PaymentPaidWebhookDispatcher>((sp, client) =>
            client.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PaymentPaidWebhookOptions>>()
                .Value.TimeoutSeconds))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        if (ConfigProvider.config.GetValue<bool>("PaymentPaidWebhook:Enabled"))
            services.AddHostedService<PaymentPaidWebhookPublisher>();

        var boxyDeliverySyncEnabled =
            ConfigProvider.config.GetValue<bool?>("BoxyDeliverySync:Enabled") ?? backgroundJobsEnabled;

        if (backgroundJobsEnabled)
        {
            services.AddHostedService<ProductStatusSyncService>();
            services.AddHostedService<PaymentReconciliationService>();
        }

        // Boxy sync can be enabled on its own for local UAT work without turning on every
        // live-provider background job.
        if (boxyDeliverySyncEnabled)
        {
            services.AddHostedService<BoxyDeliverySyncService>();
        }

        // Per-request activity logging: a middleware buffers one record per authenticated
        // request into an in-memory queue; the publisher resolves the user's name and ships
        // the batch to an external API off the request path. Opt-in via UserActivityLog:Enabled.
        services.AddOptions<UserActivityLogOptions>()
            .Bind(ConfigProvider.config.GetSection(UserActivityLogOptions.SectionName))
            .Validate(o => !o.Enabled ||
                           (Uri.TryCreate(o.ExternalApiUrl, UriKind.Absolute, out var uri) &&
                            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)),
                "UserActivityLog:ExternalApiUrl must be an absolute http(s) URL when UserActivityLog:Enabled is true.")
            .Validate(o => o.QueueCapacity >= 128, "UserActivityLog:QueueCapacity must be at least 128.")
            .Validate(o => o.BatchSize is >= 1 and <= 1000, "UserActivityLog:BatchSize must be between 1 and 1000.")
            .Validate(o => o.FlushIntervalSeconds is >= 1 and <= 120, "UserActivityLog:FlushIntervalSeconds must be between 1 and 120.")
            .Validate(o => o.HttpTimeoutSeconds is >= 1 and <= 120, "UserActivityLog:HttpTimeoutSeconds must be between 1 and 120.")
            .Validate(o => o.MaxRequestBodyBytes >= 0, "UserActivityLog:MaxRequestBodyBytes cannot be negative.")
            .ValidateOnStart();
        services.AddSingleton<IUserActivityLogQueue, UserActivityLogQueue>();

        var userActivityLoggingEnabled =
            ConfigProvider.config.GetValue<bool>($"{UserActivityLogOptions.SectionName}:Enabled");
        if (userActivityLoggingEnabled)
        {
            var activityLogHttpTimeout = TimeSpan.FromSeconds(Math.Clamp(
                ConfigProvider.config.GetValue<int?>($"{UserActivityLogOptions.SectionName}:HttpTimeoutSeconds") ?? 10, 1, 120));

            services.AddHttpClient(UserActivityLogPublisher.HttpClientName, client =>
                {
                    // The standard resilience handler owns per-attempt and total timeouts.
                    client.Timeout = Timeout.InfiniteTimeSpan;
                })
                .AddStandardResilienceHandler(options =>
                {
                    options.AttemptTimeout.Timeout = activityLogHttpTimeout;
                    options.TotalRequestTimeout.Timeout = activityLogHttpTimeout * 5;
                    options.CircuitBreaker.SamplingDuration = activityLogHttpTimeout * 10;
                });

            services.AddHostedService<UserActivityLogPublisher>();
        }

        services.AddScoped<IOTPServices, OTPService>();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddScoped<Hassa_Backend.Services.Accounting.AccountingService>();
        services.AddScoped<Hassa_Backend.Services.Dashboard.DashboardService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthServices, AuthService>();
        services.AddScoped<IRolePermissionService, RolePermissionService>();
        services.AddScoped<IUserAccountService, UserAccountService>();

        services.AddScoped<IFileStorageService, FileStorageService>();

        services.AddScoped<ICustomerAuthServices, CustomerAuthService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IAttachmentsService, AttachmentsService>();
        
        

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
