using Hassa_Backend.Data;
using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.BackgroundJobs;

/// <summary>
/// Periodically refreshes Product.OutOfStock from each product's upstream provider (Nojoom/LikeCard)
/// so the catalog stops advertising items the provider can no longer fulfill. A product the provider
/// reports unavailable is also unpublished (Product.IsPublished = false), since some listing/search
/// paths only check IsPublished rather than OutOfStock. Re-publishing a product that comes back in
/// stock is left to an admin, not done automatically here.
/// </summary>
public sealed class ProductStatusSyncService(
    IServiceScopeFactory scopeFactory,
    IOptions<ProductSyncOptions> options,
    ILogger<ProductStatusSyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                await SyncOnceAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Product status sync run failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SyncOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppData>();
        var catalogProviderFactory = scope.ServiceProvider.GetRequiredService<ICatalogProviderFactory>();

        var products = await context.Products
            .Where(p => !p.IsDeleted)
            .ToListAsync(cancellationToken);

        var updated = 0;

        foreach (var product in products)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var provider = catalogProviderFactory.Resolve(product.Source);
                var snapshot = await provider.GetProductAsync(product.ApiProductId, cancellationToken);

                // A product that disappeared from the provider catalog must not remain
                // purchasable. NotFound snapshots deliberately report OutOfStock=true.
                var needsUnpublish = snapshot.OutOfStock && product.IsPublished;
                var likeCardActualPrice = product.Source == ProductSource.LikeCard
                    ? snapshot.ReferencePrice
                    : null;
                var actualPriceChanged = likeCardActualPrice.HasValue
                    && product.CardActualPrice != likeCardActualPrice;
                var actualCurrencyChanged = likeCardActualPrice.HasValue
                    && !string.Equals(product.CardCurrency, "USD", StringComparison.OrdinalIgnoreCase);

                if (snapshot.OutOfStock == product.OutOfStock
                    && !needsUnpublish
                    && !actualPriceChanged
                    && !actualCurrencyChanged)
                    continue;

                product.OutOfStock = snapshot.OutOfStock;
                if (snapshot.OutOfStock)
                    product.IsPublished = false;
                if (likeCardActualPrice.HasValue)
                {
                    product.CardActualPrice = likeCardActualPrice;
                    product.CardCurrency = "USD";
                }
                product.UpdatedAt = DateTime.UtcNow;
                updated++;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to refresh status for product {ProductId} (source {Source}, api id {ApiProductId}).",
                    product.Id, product.Source, product.ApiProductId);
            }
        }

        if (updated > 0)
            await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Product status sync: checked {Total}, updated {Updated}.", products.Count, updated);
    }
}
