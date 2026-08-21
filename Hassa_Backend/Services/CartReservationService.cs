using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.Cards;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Catalog;

namespace Hassa_Backend.Services;

public interface ICartReservationService
{
    bool RequiresProviderReservation(Product product);
    Task<IReadOnlyList<string>> ReserveAsync(
        Product product,
        int quantity,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Keeps provider inventory concerns behind the existing cart API. Nojoom supports a real
/// per-card hold, so one provider hold is acquired for every cart unit. Providers without a
/// hold endpoint are checked for live availability and remain protected by the same checkout
/// revalidation path.
/// </summary>
public sealed class CartReservationService(
    ICardsService cardsService,
    ICatalogProviderFactory catalogProviderFactory,
    IHostEnvironment environment,
    ILogger<CartReservationService> logger) : ICartReservationService
{
    public bool RequiresProviderReservation(Product product)
        => product.Source == ProductSource.Nojoom
           && product.ProductType is ProductType.Card
               or ProductType.CardPremium
               or ProductType.Subscription;

    public async Task<IReadOnlyList<string>> ReserveAsync(
        Product product,
        int quantity,
        CancellationToken cancellationToken = default)
    {
        if (quantity <= 0)
            return [];

        if (environment.IsEnvironment("Testing"))
            return RequiresProviderReservation(product)
                ? Enumerable.Range(0, quantity).Select(_ => $"test-{Guid.NewGuid():N}").ToList()
                : [];

        // Always revalidate against the provider before reserving. This prevents stale or
        // manually seeded ApiProductIds from reaching a provider mutation endpoint.
        var snapshot = await catalogProviderFactory.Resolve(product.Source)
            .GetProductAsync(product.ApiProductId, cancellationToken);

        if (!snapshot.Found || snapshot.OutOfStock)
            throw new CartException(
                $"Product '{product.Id}' is currently unavailable from its provider.",
                StatusCodes.Status409Conflict);

        if (!RequiresProviderReservation(product))
            return [];

        var reservationIds = new List<string>(quantity);
        for (var index = 0; index < quantity; index++)
        {
            CardHoldResult result;
            try
            {
                result = await cardsService.HoldCardAsync(
                    product.ApiProductId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    cancellationToken);
            }
            catch (CardsApiException ex) when (ex.ProviderStatusCode == StatusCodes.Status400BadRequest)
            {
                logger.LogWarning(
                    "Nojoom rejected a hold for product {ProductId} (API product {ApiProductId}).",
                    product.Id,
                    product.ApiProductId);

                throw new CartException(
                    $"Product '{product.Id}' could not be reserved by its provider.",
                    StatusCodes.Status409Conflict);
            }

            if (!result.IsSuccess || string.IsNullOrWhiteSpace(result.HoldId))
            {
                logger.LogWarning(
                    "Nojoom reserved only {ReservedCount} of {RequestedCount} units for product {ProductId}. " +
                    "The provider has no explicit release endpoint; partial holds will expire provider-side.",
                    reservationIds.Count,
                    quantity,
                    product.Id);

                throw new CartException(
                    $"Product '{product.Id}' could not be reserved in the requested quantity.",
                    StatusCodes.Status409Conflict);
            }

            reservationIds.Add(result.HoldId);
        }

        return reservationIds;
    }
}
