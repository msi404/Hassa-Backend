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
public sealed class E2eDataSeeder(AppData context, UserManager<User> userManager)
{
    public const string CustomerUsername = "e2e.customer";
    public const string CustomerPassword = "E2eCustomer!123";
    public const string ProductTitleEn = "E2E Test Product";

    public async Task SeedAsync()
    {
        await SeedCustomerAsync();
        await SeedCatalogAsync();
    }

    private async Task SeedCustomerAsync()
    {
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
                PlatformApiId = "e2e-platform"
            };
            context.Platforms.Add(platform);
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
    }
}
