using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Boxy;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.Deliveries;

public sealed class BoxyDeliveryDispatchService(
    AppData context,
    IBoxyClient boxyClient,
    IOptions<BoxyOptions> options,
    ILogger<BoxyDeliveryDispatchService> logger)
    : IDeliveryDispatchService
{
    public bool RequiresDispatch(Order order)
        => order.OrderItems.Any(item =>
            item.Product is
            {
                Source: ProductSource.Nojoom,
                ProductType: ProductType.Device or ProductType.DevicePremium
            });

    public decimal GetDeliveryFee(Order order)
        => RequiresDispatch(order) ? Math.Max(0, options.Value.DeliveryFee) : 0m;

    public async Task<Delivery> DispatchAsync(Order order, CancellationToken cancellationToken = default)
    {
        var sourceOrder = await context.Orders
            .AsNoTracking()
            .Include(candidate => candidate.User)
            .Include(candidate => candidate.OrderItems)
                .ThenInclude(item => item.Product)
            .Include(candidate => candidate.Payment)
            .Include(candidate => candidate.DeliveryAddress)
                .ThenInclude(address => address!.Region)
                    .ThenInclude(region => region.Province)
            .FirstOrDefaultAsync(candidate => candidate.Id == order.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Order '{order.Id}' was not found for Boxy dispatch.");

        var address = sourceOrder.DeliveryAddress
            ?? throw new InvalidOperationException("A delivery address must be selected before dispatching to Boxy.");
        if (string.IsNullOrWhiteSpace(address.Region.Province.Code))
            throw new InvalidOperationException("The delivery province does not have a Boxy province code.");
        var physicalItems = sourceOrder.OrderItems
            .Where(item => item.Product.Source == ProductSource.Nojoom &&
                           item.Product.ProductType is ProductType.Device or ProductType.DevicePremium)
            .ToList();
        if (physicalItems.Count == 0)
            throw new InvalidOperationException("Only orders containing a Nojoom device can be dispatched to Boxy.");

        var request = new BoxyCreateOrderRequest
        {
            IsFragile = false,
            ReadyToPickUp = options.Value.ReadyToPickUp,
            ShipmentFeeType = options.Value.ShipmentFeeType,
            PaymentType = order.PaymentStatus == PaymentStatus.Paid ? "PREPAID" : "COLLECT_ON_DELIVERY",
            PickUpType = options.Value.PickUpType,
            Description = BuildDescription(sourceOrder),
            Size = options.Value.DefaultPackageSize,
            CustomId = sourceOrder.OrderNumber,
            SavedPickUpAddressUid = IsPlaceholder(options.Value.SavedPickUpAddressUid)
                ? null
                : options.Value.SavedPickUpAddressUid,
            Contact = new BoxyOrderContact
            {
                FullName = string.IsNullOrWhiteSpace(sourceOrder.RecipientName)
                    ? sourceOrder.User.FullName
                    : sourceOrder.RecipientName,
                AddressText = address.AdressText,
                Phone = IraqiPhoneNumber.Normalize(sourceOrder.PhoneNumber ?? sourceOrder.User.PhoneNumber)
                    ?? throw new InvalidOperationException("The customer's phone number is not a valid Iraqi number."),
                SecondaryPhone = IraqiPhoneNumber.Normalize(
                    sourceOrder.AdditionalPhoneNumber ?? address.SeconderyPhone),
                Email = string.IsNullOrWhiteSpace(sourceOrder.User.Email) ? null : sourceOrder.User.Email,
                RegionName = address.Region.Name,
                ProvinceCode = address.Region.Province.Code
            },
            Products = physicalItems.Select(item => new BoxyOrderProduct
            {
                Title = item.Name,
                Price = checked((long)Math.Round(
                    Math.Max(0, item.UnitPrice - item.UnitDiscount + item.UnitTax),
                    MidpointRounding.AwayFromZero)),
                Quantity = item.Quantity
            }).ToList()
        };

        var boxyOrder = await boxyClient.CreateOrderAsync(request, cancellationToken);

        var delivery = new Delivery
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            Status = request.ReadyToPickUp ? DeliveryStatus.Dispatched : DeliveryStatus.Pending,
            Provider = "Boxy",
            ExternalReference = boxyOrder.Uid,
            Notes = string.IsNullOrWhiteSpace(boxyOrder.PlatformCode)
                ? null
                : $"Boxy platform code: {boxyOrder.PlatformCode}",
            DispatchedAt = request.ReadyToPickUp ? DateTime.UtcNow : null
        };

        context.Deliveries.Add(delivery);
        logger.LogInformation(
            "Order {OrderId} dispatched through Boxy as {BoxyOrderUid}",
            order.Id,
            boxyOrder.Uid);

        return delivery;
    }

    private static string BuildDescription(Order order)
    {
        var parts = new List<string> { $"Hassa order {order.OrderNumber}" };
        if (order.PreferredDeliveryTime.HasValue)
            parts.Add($"Preferred delivery time: {order.PreferredDeliveryTime.Value}");
        if (!string.IsNullOrWhiteSpace(order.Note))
            parts.Add($"Delivery note: {order.Note}");
        if (!string.IsNullOrWhiteSpace(order.Comments))
            parts.Add($"Order comments: {order.Comments}");

        return string.Join(". ", parts);
    }

    private static bool IsPlaceholder(string? value)
        => string.IsNullOrWhiteSpace(value) ||
           string.Equals(value, "optional-pickup-address-uid", StringComparison.OrdinalIgnoreCase);
}
