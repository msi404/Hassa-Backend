using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Helpers;

/// <summary>
/// Minimal data for the Playwright API suite. It is idempotent so the test server can
/// be restarted while using the same disposable database.
/// </summary>
public sealed class E2eDataSeeder(
    AppData context,
    UserManager<User> userManager,
    RoleManager<ApplicationRole> roleManager)
{
    public const string CustomerUsername = "e2e.customer";
    public const string CustomerPassword = "E2eCustomer!123";
    public const string AdminUsername = "e2e.admin";
    public const string AdminPassword = "E2eAdmin!12345";
    public const string ProductTitleEn = "E2E Test Product";
    public const string DeviceProductTitleEn = "E2E Test Device";
    public const string NojoomSubscriptionTitleEn = "E2E Nojoom Subscription";
    public const string LikeCardSubscriptionTitleEn = "E2E LikeCard Subscription";

    public async Task SeedAsync()
    {
        await SeedCustomerAsync();
        await SeedAdminAsync();
        await SeedLocationsAsync();
        await SeedCatalogAsync();
    }

    private async Task SeedAdminAsync()
    {
        if (!await roleManager.RoleExistsAsync(Roles.Admin))
        {
            var roleResult = await roleManager.CreateAsync(new ApplicationRole { Name = Roles.Admin });
            if (!roleResult.Succeeded)
                throw new InvalidOperationException(
                    $"Unable to create the e2e admin role: {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
        }

        var admin = await userManager.FindByNameAsync(AdminUsername);
        if (admin is not null)
            return;

        admin = new User
        {
            UserName = AdminUsername,
            Email = "e2e.admin@example.test",
            PhoneNumber = "7000000001",
            FullName = "E2E Admin",
            IsOTPActivated = true
        };
        var createResult = await userManager.CreateAsync(admin, AdminPassword);
        if (!createResult.Succeeded)
            throw new InvalidOperationException(
                $"Unable to create the e2e admin: {string.Join("; ", createResult.Errors.Select(error => error.Description))}");

        var addRoleResult = await userManager.AddToRoleAsync(admin, Roles.Admin);
        if (!addRoleResult.Succeeded)
            throw new InvalidOperationException(
                $"Unable to assign the e2e admin role: {string.Join("; ", addRoleResult.Errors.Select(error => error.Description))}");
    }

    private async Task SeedLocationsAsync()
    {
        if (await context.Provinces.AnyAsync())
            return;

        context.Provinces.Add(new Province
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            Name = "Baghdad",
            Code = "E2E-BGD",
            Regions = new List<Region>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    CreatedAt = DateTime.UtcNow,
                    Name = "Karkh",
                    NameEn = "E2E Karkh",
                    Code = "E2E-BG-01"
                }
            }
        });
        await context.SaveChangesAsync();
    }

    private async Task SeedCustomerAsync()
    {
        if (!await roleManager.RoleExistsAsync(Roles.User))
        {
            var roleResult = await roleManager.CreateAsync(new ApplicationRole { Name = Roles.User });
            if (!roleResult.Succeeded)
                throw new InvalidOperationException(
                    $"Unable to create the e2e user role: {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
        }

        var customer = await userManager.FindByNameAsync(CustomerUsername);
        if (customer is null)
        {
            customer = new User
            {
                UserName = CustomerUsername,
                Email = "e2e.customer@example.test",
                PhoneNumber = "7000000000",
                FullName = "E2E Customer",
                IsOTPActivated = true
            };

            var result = await userManager.CreateAsync(customer, CustomerPassword);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Unable to create e2e customer: {string.Join("; ", result.Errors.Select(e => e.Description))}");

            var roleResult = await userManager.AddToRoleAsync(customer, Roles.User);
            if (!roleResult.Succeeded)
                throw new InvalidOperationException($"Unable to assign e2e customer role: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
        }
        else if (!customer.IsOTPActivated)
        {
            customer.IsOTPActivated = true;
            await userManager.UpdateAsync(customer);
        }
    }

    private async Task SeedCatalogAsync()
    {
        if (!await context.Banners.AnyAsync())
        {
            context.Banners.AddRange(
                new Banner
                {
                    Id = Guid.NewGuid(),
                    CreatedAt = DateTime.UtcNow,
                    Title = "بانر البطاقات للاختبار",
                    TitleEn = "E2E Card Banner",
                    Description = "بانر اختبار صفحة البطاقات.",
                    DescriptionEn = "Card page test banner.",
                    ImagePath = "/images/banners/e2e-card.png",
                    Location = BannerLocation.Card
                },
                new Banner
                {
                    Id = Guid.NewGuid(),
                    CreatedAt = DateTime.UtcNow,
                    Title = "بانر الأجهزة للاختبار",
                    TitleEn = "E2E Devices Banner",
                    Description = "بانر اختبار صفحة الأجهزة.",
                    DescriptionEn = "Devices page test banner.",
                    ImagePath = "/images/banners/e2e-devices.png",
                    Location = BannerLocation.Devices
                });
        }

        var platformType = await context.PlatformTypes.FirstOrDefaultAsync(type => type.NameEn == "E2E Platform Type");
        if (platformType is null)
        {
            platformType = new PlatformType
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Name = "نوع منصة الاختبار",
                NameEn = "E2E Platform Type",
                ImagePath = "/images/platform-types/e2e.png"
            };
            context.PlatformTypes.Add(platformType);
        }

        var brand = await context.Brands.FirstOrDefaultAsync(b => b.TitleEn == "E2E Brand");
        if (brand is null)
        {
            brand = new Brand
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Title = "علامة الاختبار",
                TitleEn = "E2E Brand",
                ImagePath = "/images/e2e-brand.png"
            };
            context.Brands.Add(brand);
        }

        var platform = await context.Platforms.FirstOrDefaultAsync(p => p.NameEn == "E2E Platform");
        if (platform is null)
        {
            platform = new Platform
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Name = "منصة الاختبار",
                NameEn = "E2E Platform",
                ImagePath = "/images/e2e-platform.png",
                PlatformApiId = "e2e-platform",
                PlatformTypeId = platformType.Id
            };
            context.Platforms.Add(platform);
        }
        else if (platform.PlatformTypeId is null)
        {
            platform.PlatformTypeId = platformType.Id;
        }

        await context.SaveChangesAsync();

        if (!await context.Products.AnyAsync(p => p.TitleEn == ProductTitleEn))
        {
            context.Products.Add(new Product
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Title = "منتج الاختبار",
                TitleEn = ProductTitleEn,
                Description = "E2E fixture",
                DescriptionEn = "E2E fixture",
                Instructions = "No external fulfillment.",
                InstructionsEn = "No external fulfillment.",
                ApiProductId = 900001,
                IsPublished = true,
                Source = ProductSource.Nojoom,
                ProductType = ProductType.Card,
                Currency = "IQD",
                Price = 1_000m,
                DiscountAmount = 100m,
                TaxAmount = 50m,
                CartLimit = 10m,
                ImagePath = "/images/e2e-product.png",
                BrandId = brand.Id,
                PlatformId = platform.Id
            });
            await context.SaveChangesAsync();
        }

        if (!await context.Products.AnyAsync(p => p.TitleEn == DeviceProductTitleEn))
        {
            context.Products.Add(new Product
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Title = DeviceProductTitleEn,
                TitleEn = DeviceProductTitleEn,
                Description = "E2E physical device fixture",
                DescriptionEn = "E2E physical device fixture",
                Instructions = "Requires physical delivery.",
                InstructionsEn = "Requires physical delivery.",
                ApiProductId = 900002,
                IsPublished = true,
                OrderIndex = 2,
                Source = ProductSource.Nojoom,
                ProductType = ProductType.Device,
                Currency = "IQD",
                Price = 50_000m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                CartLimit = 2m,
                ImagePath = "/images/e2e-device.png",
                BrandId = brand.Id,
                PlatformId = platform.Id
            });
            await context.SaveChangesAsync();
        }

        if (!await context.Products.AnyAsync(p => p.TitleEn == NojoomSubscriptionTitleEn))
        {
            context.Products.Add(new Product
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Title = NojoomSubscriptionTitleEn,
                TitleEn = NojoomSubscriptionTitleEn,
                Description = "E2E Nojoom subscription fixture",
                DescriptionEn = "E2E Nojoom subscription fixture",
                Instructions = "No external fulfillment.",
                InstructionsEn = "No external fulfillment.",
                ApiProductId = 900003,
                IsPublished = true,
                OrderIndex = 3,
                Source = ProductSource.Nojoom,
                ProductType = ProductType.Subscription,
                IsSubscription = true,
                Currency = "IQD",
                Price = 5_000m,
                CartLimit = 2m,
                ImagePath = "/images/e2e-nojoom-subscription.png",
                BrandId = brand.Id,
                PlatformId = platform.Id
            });
            await context.SaveChangesAsync();
        }

        if (!await context.Products.AnyAsync(p => p.TitleEn == LikeCardSubscriptionTitleEn))
        {
            context.Products.Add(new Product
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                Title = LikeCardSubscriptionTitleEn,
                TitleEn = LikeCardSubscriptionTitleEn,
                Description = "E2E LikeCard subscription fixture",
                DescriptionEn = "E2E LikeCard subscription fixture",
                Instructions = "No external fulfillment.",
                InstructionsEn = "No external fulfillment.",
                ApiProductId = 900004,
                IsPublished = true,
                OrderIndex = 4,
                Source = ProductSource.LikeCard,
                ProductType = ProductType.Subscription,
                IsSubscription = true,
                Currency = "IQD",
                Price = 5_000m,
                CartLimit = 2m,
                ImagePath = "/images/e2e-likecard-subscription.png",
                BrandId = brand.Id,
                PlatformId = platform.Id
            });
            await context.SaveChangesAsync();
        }
    }
}
