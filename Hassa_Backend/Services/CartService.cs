using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Catalog;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Services.Payments;
using Mapster;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Hassa_Backend.Services;

public sealed class CartService(
    IUnitOfWork unitOfWork,
    ICartReservationService reservationService,
    ICatalogProviderFactory? catalogProviderFactory = null,
    ILogger<CartService>? logger = null,
    IPaymentGatewayService? paymentGatewayService = null) : ICartService
{
    public async Task<OrderDTO?> GetCartAsync(CancellationToken cancellationToken = default)
    {
        var cart = await LoadCartAsync(RequireUserId(), trackChanges: false, cancellationToken);
        if (cart is not null)
            await HydrateMissingLikeCardPricesAsync(cart, cancellationToken);

        return cart is null ? null : ToCartDto(cart);
    }

    public async Task<OrderDTO> AddItemAsync(AddCartItemDTO dto, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var product = await unitOfWork.Product
            .FindByCondition(p => p.Id == dto.ProductId, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ResourceNotFoundException($"Product '{dto.ProductId}' was not found.");
        await LoadProductPlatformsAsync([product], trackChanges: false, cancellationToken);

        var cart = await LoadCartAsync(userId, trackChanges: true, cancellationToken);
        EnsureCartIsEditable(cart);
        var existingItem = cart?.OrderItems.FirstOrDefault(i => i.ProductId == product.Id);
        var requestedQuantity = (existingItem?.Quantity ?? 0) + dto.Quantity;
        EnsureProductCanBeReserved(product, requestedQuantity, cart);

        var reservationsNeeded = reservationService.RequiresProviderReservation(product)
            ? Math.Max(0, requestedQuantity - (existingItem?.ProviderReservationIds.Count ?? 0))
            : 1;
        var reservations = await reservationService.ReserveAsync(product, reservationsNeeded, cancellationToken);

        await unitOfWork.ExecuteWithTransactionLockAsync(cart?.Id ?? userId, async ct =>
        {
            if (cart is not null)
                await EnsureCartStillDraftAsync(cart.Id, ct);

            if (cart is null)
            {
                cart = new Order
                {
                    Id = Guid.NewGuid(),
                    CreatedAt = DateTime.UtcNow,
                    UserId = userId,
                    Status = OrderStatus.Draft,
                    PaymentStatus = PaymentStatus.Pending,
                    Currency = product.Currency,
                    OrderNumber = Order.GenerateNumber()
                };
                var item = cart.AddOrIncrementItem(product, dto.Quantity);
                item.AddProviderReservations(reservations);
                unitOfWork.Order.Create(cart);
            }
            else
            {
                var itemIsNew = cart.OrderItems.All(i => i.ProductId != product.Id);
                var item = cart.AddOrIncrementItem(product, dto.Quantity);
                item.AddProviderReservations(reservations);
                if (itemIsNew)
                    unitOfWork.OrderItem.Create(item);
                cart.UpdatedAt = DateTime.UtcNow;
            }

            return true;
        }, cancellationToken);

        return ToCartDto(cart!, [product]);
    }

    public async Task<OrderDTO> AddOfferAsync(Guid offerId, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var now = DateTime.UtcNow;

        var offer = await unitOfWork.Offer
            .FindByCondition(o => o.Id == offerId, trackChanges: false)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Include(o => o.Items.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ResourceNotFoundException($"Offer '{offerId}' was not found.");

        var unavailableReason = OfferAvailability.GetOfferUnavailableReason(offer, now);
        if (unavailableReason is not null)
            throw new CartException(
                $"This offer cannot be added because {unavailableReason}.",
                StatusCodes.Status409Conflict);

        var products = offer.Items
            .OrderBy(i => i.DisplayOrder)
            .Select(i => i.Product)
            .ToList();
        await LoadProductPlatformsAsync(products, trackChanges: false, cancellationToken);

        var currencies = products
            .Select(p => p.Currency.ToUpperInvariant())
            .Distinct()
            .ToList();
        if (currencies.Count != 1)
            throw new CartException("All products in an offer must use the same currency.");

        var cart = await LoadCartAsync(userId, trackChanges: true, cancellationToken);
        EnsureCartIsEditable(cart);
        if (cart?.OfferId is not null)
            throw new CartException("The cart already contains an offer.", StatusCodes.Status409Conflict);

        var offerProductIds = products.Select(p => p.Id).ToHashSet();
        if (cart is not null && cart.OrderItems.Any(i => offerProductIds.Contains(i.ProductId)))
            throw new CartException(
                "Remove existing offer products from the cart before adding this offer.",
                StatusCodes.Status409Conflict);

        foreach (var product in products)
            EnsureProductCanBeReserved(product, quantity: 1, cart);

        var reservations = new Dictionary<Guid, IReadOnlyList<string>>();
        foreach (var product in products)
            reservations[product.Id] = await reservationService.ReserveAsync(product, 1, cancellationToken);

        var discountByProductId = AllocateOfferDiscount(products, offer.DiscountPrice);

        await unitOfWork.ExecuteWithTransactionLockAsync(cart?.Id ?? userId, async ct =>
        {
            if (cart is not null)
                await EnsureCartStillDraftAsync(cart.Id, ct);

            if (cart is null)
            {
                cart = new Order
                {
                    Id = Guid.NewGuid(),
                    CreatedAt = now,
                    UserId = userId,
                    Status = OrderStatus.Draft,
                    PaymentStatus = PaymentStatus.Pending,
                    Currency = currencies[0],
                    OrderNumber = Order.GenerateNumber()
                };

                foreach (var product in products)
                {
                    var item = cart.AddOrIncrementItem(product, 1);
                    item.AddProviderReservations(reservations[product.Id]);
                }

                cart.ApplyOffer(offer.Id, discountByProductId);
                unitOfWork.Order.Create(cart);
            }
            else
            {
                if (cart.OrderItems.Count == 0)
                    cart.Currency = currencies[0];

                foreach (var product in products)
                {
                    var item = cart.AddOrIncrementItem(product, 1);
                    item.AddProviderReservations(reservations[product.Id]);
                    unitOfWork.OrderItem.Create(item);
                }

                cart.ApplyOffer(offer.Id, discountByProductId);
                cart.UpdatedAt = now;
            }

            return true;
        }, cancellationToken);

        return ToCartDto(cart!, products);
    }

    public async Task<OrderDTO?> UpdateItemAsync(Guid orderItemId, int quantity, CancellationToken cancellationToken = default)
    {
        var cart = await RequireCartAsync(cancellationToken);
        var item = cart.OrderItems.FirstOrDefault(i => i.Id == orderItemId)
            ?? throw new CartException("The cart item was not found.", StatusCodes.Status404NotFound);

        IReadOnlyList<string> reservations = [];
        if (quantity > item.Quantity)
        {
            EnsureProductCanBeReserved(item.Product, quantity, cart);
            var reservationsNeeded = reservationService.RequiresProviderReservation(item.Product)
                ? Math.Max(0, quantity - item.ProviderReservationIds.Count)
                : 1;
            reservations = await reservationService.ReserveAsync(item.Product, reservationsNeeded, cancellationToken);
        }

        await unitOfWork.ExecuteWithTransactionLockAsync(cart.Id, async ct =>
        {
            await EnsureCartStillDraftAsync(cart.Id, ct);
            cart.SetItemQuantity(orderItemId, quantity);
            item.TrimProviderReservations(quantity);
            item.AddProviderReservations(reservations);
            if (cart.OrderItems.Count == 0)
            {
                cart.ClearDeliveryInformation();
                unitOfWork.OrderItem.Delete(item);
                DeleteCart(cart);
            }
            else
            {
                cart.UpdatedAt = DateTime.UtcNow;
            }
            return true;
        }, cancellationToken);

        return cart.OrderItems.Count == 0 ? null : ToCartDto(cart);
    }

    public async Task<OrderDTO?> RemoveItemAsync(Guid orderItemId, CancellationToken cancellationToken = default)
    {
        var cart = await RequireCartAsync(cancellationToken);

        var item = cart.OrderItems.FirstOrDefault(i => i.Id == orderItemId)
            ?? throw new CartException("The cart item was not found.", StatusCodes.Status404NotFound);

        await unitOfWork.ExecuteWithTransactionLockAsync(cart.Id, async ct =>
        {
            await EnsureCartStillDraftAsync(cart.Id, ct);
            cart.RemoveItem(orderItemId);
            unitOfWork.OrderItem.Delete(item);
            if (cart.OrderItems.Count == 0)
            {
                cart.ClearDeliveryInformation();
                DeleteCart(cart);
            }
            else
            {
                cart.UpdatedAt = DateTime.UtcNow;
            }
            return true;
        }, cancellationToken);

        return cart.OrderItems.Count == 0 ? null : ToCartDto(cart);
    }

    public async Task<OrderDTO?> ClearAsync(CancellationToken cancellationToken = default)
    {
        var cart = await LoadCartAsync(RequireUserId(), trackChanges: true, cancellationToken);
        if (cart is null)
            return null;

        await unitOfWork.ExecuteWithTransactionLockAsync(cart.Id, async ct =>
        {
            await EnsureCartStillDraftAsync(cart.Id, ct);
            foreach (var item in cart.OrderItems.ToList())
                unitOfWork.OrderItem.Delete(item);
            DeleteCart(cart);
            return true;
        }, cancellationToken);

        return null;
    }

    private async Task<Order?> LoadCartAsync(
        Guid userId, bool trackChanges, CancellationToken cancellationToken, bool refreshPayment = true)
    {
        var cart = await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId &&
                (o.Status == OrderStatus.Draft ||
                 ((o.Status == OrderStatus.Pending ||
                   (o.Status == OrderStatus.Rejected && o.Payment != null && o.Payment.PaymentStatus == PaymentStatus.Failed)) &&
                  o.PaymentStatus != PaymentStatus.Paid && o.PaymentStatus != PaymentStatus.Refunded &&
                  o.DeliveryId == null &&
                  (o.Payment == null || o.Payment.Provider != PaymentProvider.CashOnDelivery))), trackChanges)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Include(o => o.OrderItems.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Product)
            .OrderBy(o => o.Status == OrderStatus.Draft ? 0 : 1)
            .ThenByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (refreshPayment && cart?.PaymentId is { } paymentId)
        {
            var restored = await FailedPaymentCartRecovery.TryRestoreAsync(unitOfWork, cart.Id, cancellationToken);
            if (!restored && paymentGatewayService is not null && cart.Status == OrderStatus.Pending)
            {
                try
                {
                    // A missed/delayed webhook must not leave a declined payment locking cart
                    // edits until the next background reconciliation run.
                    await paymentGatewayService.VerifyPaymentAsync(paymentId, cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or JsonException)
                {
                    logger?.LogWarning(ex, "Could not refresh payment {PaymentId} for cart {CartId}.", paymentId, cart.Id);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    logger?.LogWarning("Payment refresh timed out for cart {CartId}.", cart.Id);
                }
            }
            return await LoadCartAsync(userId, trackChanges, cancellationToken, refreshPayment: false);
        }

        if (cart is not null)
            await LoadProductPlatformsAsync(
                cart.OrderItems.Select(item => item.Product),
                trackChanges,
                cancellationToken);

        return cart;
    }

    private async Task LoadProductPlatformsAsync(
        IEnumerable<Product> products,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var productList = products.ToList();
        var platformIds = productList.Select(product => product.PlatformId).Distinct().ToList();
        if (platformIds.Count == 0)
            return;

        var platforms = await unitOfWork.Platform
            .FindByCondition(platform => platformIds.Contains(platform.Id), trackChanges)
            .Include(platform => platform.PlatformType)
            .Include(platform => platform.PlatformParant)
                .ThenInclude(parent => parent!.PlatformType)
            .ToDictionaryAsync(platform => platform.Id, cancellationToken);

        foreach (var product in productList)
        {
            if (platforms.TryGetValue(product.PlatformId, out var platform))
                product.Platform = platform;
        }
    }

    private static OrderDTO ToCartDto(Order cart, IEnumerable<Product>? fallbackProducts = null)
    {
        var dto = cart.Adapt<OrderDTO>();
        var itemsById = cart.OrderItems.ToDictionary(item => item.Id);
        var fallbackProductsById = fallbackProducts?.ToDictionary(product => product.Id);

        foreach (var itemDto in dto.OrderItems)
        {
            if (!itemDto.Id.HasValue || !itemsById.TryGetValue(itemDto.Id.Value, out var item))
                continue;

            var product = item.Product;
            if (product is null
                && !(fallbackProductsById?.TryGetValue(item.ProductId, out product) ?? false))
                continue;

            itemDto.CartLimit = product.CartLimit;
            itemDto.ActualPrice = product.CardActualPrice;
            itemDto.ActualCurrency = product.CardCurrency;

            var leaf = product.Platform;
            if (leaf is null)
                continue;

            var platform = leaf.PlatformParant ?? leaf;
            var platformType = platform.PlatformType ?? leaf.PlatformType;

            itemDto.PlatformType = platformType is null
                ? null
                : ToCatalogSummary(platformType.Name, platformType.NameEn, platformType.ImagePath);
            itemDto.Platform = ToCatalogSummary(
                platform.Name,
                platform.NameEn,
                platform.ImagePath,
                platform.Color1,
                platform.Color2);
            itemDto.PlatformLeaf = ToCatalogSummary(
                leaf.Name,
                leaf.NameEn,
                leaf.ImagePath,
                leaf.Color1,
                leaf.Color2);
        }

        return dto;
    }

    private static CartItemCatalogSummaryDTO ToCatalogSummary(
        string title,
        string titleEn,
        string imagePath,
        string? color1 = null,
        string? color2 = null) => new()
        {
            Title = title,
            TitleEn = titleEn,
            ImagePath = imagePath,
            Color1 = color1,
            Color2 = color2
        };

    private async Task HydrateMissingLikeCardPricesAsync(
        Order cart,
        CancellationToken cancellationToken)
    {
        var products = cart.OrderItems
            .Select(item => item.Product)
            .Where(product => product.Source == ProductSource.LikeCard
                              && (!product.CardActualPrice.HasValue
                                  || string.IsNullOrWhiteSpace(product.CardCurrency)))
            .DistinctBy(product => product.Id)
            .ToList();

        foreach (var product in products)
        {
            try
            {
                var actualPrice = product.CardActualPrice;
                if (!actualPrice.HasValue)
                {
                    if (catalogProviderFactory is null)
                        continue;

                    var snapshot = await catalogProviderFactory.Resolve(ProductSource.LikeCard)
                        .GetProductAsync(product.ApiProductId, cancellationToken);
                    actualPrice = snapshot.ReferencePrice;
                }

                if (!actualPrice.HasValue)
                    continue;

                const string actualCurrency = "USD";
                product.CardActualPrice = actualPrice;
                product.CardCurrency = actualCurrency;

                await unitOfWork.Product
                    .FindByCondition(candidate => candidate.Id == product.Id, trackChanges: false)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(candidate => candidate.CardActualPrice, actualPrice)
                            .SetProperty(candidate => candidate.CardCurrency, actualCurrency),
                        cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    ex,
                    "Could not resolve the USD actual price for LikeCard product {ProductId}.",
                    product.Id);
            }
        }
    }

    private async Task EnsureCartStillDraftAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var isStillDraft = await unitOfWork.Order
            .FindByCondition(order => order.Id == orderId && order.Status == OrderStatus.Draft, trackChanges: false)
            .AnyAsync(cancellationToken);
        if (!isStillDraft)
            throw new CartException("This cart is already being checked out.", StatusCodes.Status409Conflict);
    }

    private async Task<Order> RequireCartAsync(CancellationToken cancellationToken)
    {
        var cart = await LoadCartAsync(RequireUserId(), trackChanges: true, cancellationToken)
            ?? throw new CartException("The cart is empty.", StatusCodes.Status404NotFound);
        EnsureCartIsEditable(cart);
        return cart;
    }

    private static void EnsureCartIsEditable(Order? cart)
    {
        if (cart is not null && cart.Status != OrderStatus.Draft)
            throw new CartException("This cart is already being checked out.", StatusCodes.Status409Conflict);
    }

    private void DeleteCart(Order cart)
    {
        // Setting the soft-delete fields directly avoids EF cascading a tracked order deletion
        // into the failed payment attempts that must remain available for audit/callbacks.
        cart.IsDeleted = true;
        cart.DeletedAt = DateTime.UtcNow;
        unitOfWork.Order.Update(cart);
    }

    private static void EnsureProductCanBeReserved(Product product, int quantity, Order? cart)
    {
        var unavailableReason = OfferAvailability.GetProductUnavailableReason(product);
        if (unavailableReason is not null)
            throw new CartException(
                $"Product '{product.Id}' is unavailable because {unavailableReason}.",
                StatusCodes.Status409Conflict);

        if (product.CartLimit > 0 && quantity > product.CartLimit)
            throw new CartException(
                $"The maximum quantity allowed for product '{product.Id}' is {product.CartLimit:0.##}.",
                StatusCodes.Status400BadRequest);

        if (cart is not null
            && cart.OrderItems.Count > 0
            && !string.Equals(cart.Currency, product.Currency, StringComparison.OrdinalIgnoreCase))
            throw new CartException("All cart items must use the same currency.");
    }

    private static IReadOnlyDictionary<Guid, decimal> AllocateOfferDiscount(
        IReadOnlyCollection<Product> products,
        decimal requestedDiscount)
    {
        var weighted = products
            .Select(product => new
            {
                product.Id,
                AvailableAmount = Math.Max(0, product.Price - product.DiscountAmount)
            })
            .ToList();
        var availableTotal = weighted.Sum(item => item.AvailableAmount);
        var discount = decimal.Round(
            Math.Min(Math.Max(0, requestedDiscount), availableTotal),
            2,
            MidpointRounding.AwayFromZero);

        if (availableTotal <= 0 || discount <= 0)
            return weighted.ToDictionary(item => item.Id, _ => 0m);

        var shares = weighted
            .Select(item =>
            {
                var raw = discount * item.AvailableAmount / availableTotal;
                var roundedDown = decimal.Floor(raw * 100m) / 100m;
                return new
                {
                    item.Id,
                    item.AvailableAmount,
                    Raw = raw,
                    Amount = Math.Min(roundedDown, item.AvailableAmount)
                };
            })
            .ToList();

        var result = shares.ToDictionary(item => item.Id, item => item.Amount);
        var remaining = discount - result.Values.Sum();
        foreach (var share in shares.OrderByDescending(item => item.Raw - item.Amount))
        {
            if (remaining < 0.01m)
                break;

            var increment = Math.Min(0.01m, share.AvailableAmount - result[share.Id]);
            if (increment <= 0)
                continue;

            result[share.Id] += increment;
            remaining -= increment;
        }

        return result;
    }

    private static Guid RequireUserId()
        => CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");
}
