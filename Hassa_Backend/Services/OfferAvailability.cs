using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Services;

public static class OfferAvailability
{
    public static bool IsProductAvailable(Product? product)
        => product is not null
           && !product.IsDeleted
           && product.IsPublished
           && !product.OutOfStock;

    public static string? GetProductUnavailableReason(Product? product)
    {
        if (product is null)
            return "the product no longer exists";
        if (product.IsDeleted)
            return "the product was deleted";
        if (!product.IsPublished)
            return "the product is not published";
        if (product.OutOfStock)
            return "the product is out of stock";

        return null;
    }

    public static string? GetOfferUnavailableReason(Offer offer, DateTime now)
    {
        if (offer.IsDeleted)
            return "the offer was deleted";

        var items = offer.Items.Where(item => !item.IsDeleted).ToList();
        if (items.Count == 0)
            return "the offer contains no products";

        var unavailableItem = items.FirstOrDefault(item => !IsProductAvailable(item.Product));
        if (unavailableItem is not null)
        {
            return $"product '{unavailableItem.ProductId}' is unavailable because " +
                   GetProductUnavailableReason(unavailableItem.Product);
        }

        if (!offer.IsActive)
            return "the offer is disabled";
        if (now < offer.StartDate)
            return "the offer has not started";
        if (now > offer.EndDate)
            return "the offer has expired";

        return null;
    }
}
