using AspNetCoreRateLimit;
using FreeMapper;
using FreeMediator;
using Hassa_Backend.Data;
using Hassa_Backend.Entities.Models;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Repositories;
using Marvin.Cache.Headers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Extensions;

public static class ServiceExtensions
{
    extension(IServiceCollection serviceCollection)
    {
        public void ConfigureRateLimitingOptions()
        {
            var rateLimitRules = new List<RateLimitRule>
            {
                new RateLimitRule
                {
                    Endpoint = "*",
                    Limit = 250,
                    Period = "5m"
                }
            };

            serviceCollection.Configure<IpRateLimitOptions>(opt =>
            {
                opt.GeneralRules = rateLimitRules;
            });
        }
        
        public void ConfigureResponseCaching()
        {
            serviceCollection.AddResponseCaching();
        }

        public void ConfigureHttpCacheHeaders()
        {
            serviceCollection.AddHttpCacheHeaders(expirationOpt =>
            {
                expirationOpt.MaxAge = 100;
                expirationOpt.CacheLocation = CacheLocation.Public;
            });
        }

        public void ConfigureCors()
        {
            serviceCollection.AddCors(options =>
            {
                options.AddPolicy("CorsPolicy", builder =>
                {
                    builder.AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowAnyOrigin();
                });
            });
        }

        public void ConfigureIisIntegration()
        {
            serviceCollection.Configure<IISOptions>(options => { });
        }

        public void ConfigureMediator()
        {
            serviceCollection.AddMediator(cfg =>
            {
                cfg.RegisterServicesFromAssemblyContaining<Program>();
            });
        }

        public void ConfigureDependencyInjection()
        {
            serviceCollection.AddScoped<IProductRepository, ProductRepository>();
            serviceCollection.AddScoped<IOrderRepository, OrderRepository>();
            serviceCollection.AddScoped<IPricingRepository, PricingRepository>();
            serviceCollection.AddScoped<IRepositoryManger, RepositoryManger>();
            serviceCollection.AddSingleton<IRateLimitCounterStore, MemoryCacheRateLimitCounterStore>();
            serviceCollection.AddSingleton<IIpPolicyStore, MemoryCacheIpPolicyStore>();
            serviceCollection.AddSingleton<IRateLimitConfiguration, RateLimitConfiguration>();
            serviceCollection.AddSingleton<IProcessingStrategy, AsyncKeyLockProcessingStrategy>();
        }

        public void ConfigureMapper()
        {
            serviceCollection.AddFreeMapper(typeof(Program));
        }

        public void ConfigureSqlConnection(string connectionString)
        {
            serviceCollection.AddDbContext<RepositoryContext>(options =>
            {
                options.UseSqlServer(connectionString);
            });
        }

        public void ConfigureIdentity()
        {
            var builder = serviceCollection.AddIdentity<User, IdentityRole>(o =>
                {
                    o.Password.RequireDigit = true;
                    o.Password.RequireLowercase = false;
                    o.Password.RequireUppercase = false;
                    o.Password.RequireNonAlphanumeric = false;
                    o.Password.RequiredLength = 10;
                    o.User.RequireUniqueEmail = true;
                })
                .AddEntityFrameworkStores<RepositoryContext>()
                .AddDefaultTokenProviders();
        }
    }

    extension(IConfiguration configuration)
    {
        public string GetDefaultConnectionString()
        {
            return configuration.GetConnectionString("sqlConnection")!;
        }
    }
}