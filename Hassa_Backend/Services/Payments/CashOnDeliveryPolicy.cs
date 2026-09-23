using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.Payments;

public static class CashOnDeliveryPolicy
{
    public static void Validate(Order order, bool paymentMethodSelected = false, bool savePaymentMethod = false)
    {
        ValidateItems(order, paymentMethodSelected, savePaymentMethod);
        if (!string.Equals(order.Currency, "IQD", StringComparison.OrdinalIgnoreCase) ||
            order.TotalAmount <= 0 || order.TotalAmount != decimal.Truncate(order.TotalAmount) ||
            order.TotalAmount > long.MaxValue)
            throw new BadRequestException("Cash on delivery requires a positive total in whole Iraqi dinars.");
        if (!order.DeliveryAddressId.HasValue)
            throw new BadRequestException("Cash on delivery requires a delivery address.");
    }

    public static void ValidateItems(Order order, bool paymentMethodSelected = false, bool savePaymentMethod = false)
    {
        if (paymentMethodSelected || savePaymentMethod)
            throw new BadRequestException("Cash on delivery cannot use or save a card.");
        if (order.OrderItems.Count == 0 || order.OrderItems.Any(item =>
                item.Product.Source != ProductSource.Nojoom ||
                item.Product.ProductType is not (ProductType.Device or ProductType.DevicePremium) ||
                item.Product.IsSubscription || item.Quantity <= 0))
            throw new BadRequestException("Cash on delivery is available only for physical Nojoom device orders. Purchase digital products separately.");
    }
}
