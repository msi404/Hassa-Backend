using Hassa_Backend.Exceptions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Services.Payments;
using Hassa_Backend.Services.Deliveries;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Services;

public sealed class CheckoutService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayService paymentGatewayService,
    IPromotionService promotionService,
    ICartReservationService reservationService,
    IDeliveryDispatchService deliveryDispatchService,
    UserManager<User> userManager) : ICheckoutService
{
    public async Task<DeliveryInformationResponse> SaveDeliveryInformationAsync(
        DeliveryInformationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        var orderId = await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId && o.Status == OrderStatus.Draft, trackChanges: false)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The cart is empty.");

        var preferredDeliveryTime = request.PreferredDeliveryTime
            ?? throw new InvalidOperationException("Preferred delivery time is required.");

        Order order = null!;
        await unitOfWork.ExecuteWithTransactionLockAsync(orderId, async ct =>
        {
            order = await unitOfWork.Order
                .FindByCondition(candidate => candidate.Id == orderId && candidate.UserId == userId, trackChanges: true)
                .IgnoreQueryFilters()
                .Where(candidate => !candidate.IsDeleted)
                .Include(candidate => candidate.OrderItems.Where(item => !item.IsDeleted))
                .SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("The cart is empty.");
            if (order.Status != OrderStatus.Draft)
                throw new InvalidOperationException("This cart is already being checked out.");
            if (order.OrderItems.Count == 0)
                throw new InvalidOperationException("The cart is empty.");

            order.RecipientName = request.RecipientName.Trim();
            order.PhoneNumber = request.PhoneNumber.Trim();
            order.AdditionalPhoneNumber = NormalizeOptionalText(request.AdditionalPhoneNumber);
            order.PreferredDeliveryTime = preferredDeliveryTime;
            order.Note = NormalizeOptionalText(request.Note);
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return true;
        }, cancellationToken);

        return new DeliveryInformationResponse
        {
            RecipientName = order.RecipientName ?? string.Empty,
            PhoneNumber = order.PhoneNumber ?? string.Empty,
            AdditionalPhoneNumber = order.AdditionalPhoneNumber,
            PreferredDeliveryTime = preferredDeliveryTime,
            Note = order.Note
        };
    }

    public async Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        if (request.PaymentMethodId.HasValue && request.SavePaymentMethod)
            throw new InvalidOperationException("Choose an existing payment method or save a new one, not both.");

        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        var orderId = await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId && o.Status == OrderStatus.Draft, trackChanges: false)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The cart is empty.");

        // Resolved up front (before any lock is taken) so its id can be included as a second
        // advisory-lock key alongside the order - EvaluateAsync's usage-limit check and the
        // order being persisted into a counted status must be serialized per promotion across
        // concurrent checkouts, not just per order (M-12).
        Guid? promotionId = null;
        if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            promotionId = await promotionService.FindPromotionIdByCodeAsync(request.PromoCode, cancellationToken)
                ?? throw new InvalidOperationException("The promo code was not found.");
        }
        var lockKeys = promotionId.HasValue ? new[] { orderId, promotionId.Value } : new[] { orderId };

        Order order = null!;
        await unitOfWork.ExecuteWithTransactionLockAsync(lockKeys, async ct =>
        {
            // Reload only after acquiring the order lock. A cart mutation that started first may
            // have committed while checkout was waiting, and its latest items/prices must be the
            // snapshot used for validation, charging, and fulfillment.
            order = await unitOfWork.Order
                .FindByCondition(candidate => candidate.Id == orderId && candidate.UserId == userId, trackChanges: true)
                .IgnoreQueryFilters()
                .Where(candidate => !candidate.IsDeleted)
                .Include(candidate => candidate.OrderItems.Where(item => !item.IsDeleted))
                    .ThenInclude(item => item.Product)
                .SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("The cart is empty.");

            if (order.Status != OrderStatus.Draft)
                throw new InvalidOperationException("This cart is already being checked out.");
            if (order.OrderItems.Count == 0)
                throw new InvalidOperationException("The cart is empty.");

            await EnsureOfferIsAvailableAsync(order, ct);

            if (request.Provider == PaymentProvider.CashOnDelivery)
                CashOnDeliveryPolicy.ValidateItems(order, request.PaymentMethodId.HasValue, request.SavePaymentMethod);

            var requiresDeliveryAddress = deliveryDispatchService.RequiresDispatch(order);
            order.SetDeliveryFee(requiresDeliveryAddress
                ? deliveryDispatchService.GetDeliveryFee(order)
                : 0m);
            if (requiresDeliveryAddress && !request.DeliveryAddressId.HasValue)
                throw new InvalidOperationException("A delivery address is required for device purchases.");
            if (requiresDeliveryAddress && !HasValidDeliveryInformation(order))
                throw new InvalidOperationException("Delivery information is required for device purchases.");

            if (request.DeliveryAddressId.HasValue)
            {
                var deliveryAddressExists = await unitOfWork.ClientAddress
                    .FindByCondition(
                        address => address.Id == request.DeliveryAddressId.Value && address.UserId == userId,
                        trackChanges: false)
                    .AnyAsync(ct);
                if (!deliveryAddressExists)
                    throw new InvalidOperationException("The selected delivery address was not found.");
            }

            PromotionEvaluation? promotion = null;
            if (!string.IsNullOrWhiteSpace(request.PromoCode))
            {
                if (order.OfferId.HasValue)
                    throw new InvalidOperationException("Promo codes cannot be combined with an offer.");

                var user = await userManager.FindByIdAsync(userId.ToString())
                    ?? throw new InvalidOperationException("The current user was not found.");
                promotion = await promotionService.EvaluateAsync(
                    request.PromoCode,
                    userId,
                    user.PhoneNumber,
                    order.OrderItems.ToList(),
                    ct);
            }

            await EnsureProductReservationsAsync(order, ct);

            if (string.IsNullOrWhiteSpace(order.OrderNumber))
                order.OrderNumber = Order.GenerateNumber();
            order.Comments = request.Comments ?? order.Comments;
            order.DeliveryAddressId = request.DeliveryAddressId;
            order.UpdatedAt = DateTime.UtcNow;
            if (promotion is null)
                order.ClearPromotion();
            else
                order.ApplyPromotion(promotion.PromotionId, promotion.DiscountAmount);
            if (request.Provider == PaymentProvider.CashOnDelivery)
                CashOnDeliveryPolicy.Validate(order, request.PaymentMethodId.HasValue, request.SavePaymentMethod);
            // Freeze the cart before contacting the payment provider. Cart mutations use the
            // same order lock, keeping the charged amount and fulfilled item snapshot identical.
            order.Status = OrderStatus.Pending;
            unitOfWork.Order.Update(order);
            return true;
        }, cancellationToken);

        return await InitiatePaymentAsync(order, request, OrderStatus.Draft, cancellationToken);
    }

    public async Task<CheckoutResponse> InstantCheckoutAsync(
        InstantCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.PaymentMethodId.HasValue && request.SavePaymentMethod)
            throw new InvalidOperationException("Choose an existing payment method or save a new one, not both.");

        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        var product = await unitOfWork.Product
            .FindByCondition(candidate => candidate.Id == request.ProductId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ResourceNotFoundException($"Product '{request.ProductId}' was not found.");

        EnsureProductCanBeCheckedOut(product, request.Quantity);

        var now = DateTime.UtcNow;
        var order = new Order
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
            UserId = userId,
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending,
            Currency = product.Currency,
            OrderNumber = Order.GenerateNumber(),
            Comments = request.Comments ?? string.Empty,
            DeliveryAddressId = request.DeliveryAddressId
        };
        var orderItem = order.AddOrIncrementItem(product, request.Quantity);
        orderItem.Product = product;

        if (request.Provider == PaymentProvider.CashOnDelivery)
            CashOnDeliveryPolicy.ValidateItems(order, request.PaymentMethodId.HasValue, request.SavePaymentMethod);

        if (request.DeliveryInformation is not null)
            ApplyDeliveryInformation(order, request.DeliveryInformation);

        var requiresDeliveryAddress = deliveryDispatchService.RequiresDispatch(order);
        order.SetDeliveryFee(requiresDeliveryAddress
            ? deliveryDispatchService.GetDeliveryFee(order)
            : 0m);
        if (requiresDeliveryAddress && !request.DeliveryAddressId.HasValue)
            throw new InvalidOperationException("A delivery address is required for device purchases.");
        if (requiresDeliveryAddress && !HasValidDeliveryInformation(order))
            throw new InvalidOperationException("Delivery information is required for device purchases.");

        if (request.DeliveryAddressId.HasValue)
        {
            var deliveryAddressExists = await unitOfWork.ClientAddress
                .FindByCondition(
                    address => address.Id == request.DeliveryAddressId.Value && address.UserId == userId,
                    trackChanges: false)
                .AnyAsync(cancellationToken);
            if (!deliveryAddressExists)
                throw new InvalidOperationException("The selected delivery address was not found.");
        }

        await EnsureProductReservationsAsync(order, cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.PromoCode))
        {
            var user = await userManager.FindByIdAsync(userId.ToString())
                ?? throw new InvalidOperationException("The current user was not found.");
            var promotionId = await promotionService.FindPromotionIdByCodeAsync(request.PromoCode, cancellationToken)
                ?? throw new InvalidOperationException("The promo code was not found.");

            // Evaluate and apply the promotion, then create the order, under the promotion's own
            // advisory lock so concurrent checkouts for the same code can't all observe the
            // pre-race usage count and all pass (M-12).
            await unitOfWork.ExecuteWithTransactionLockAsync(promotionId, async ct =>
            {
                var promotion = await promotionService.EvaluateAsync(
                    request.PromoCode,
                    userId,
                    user.PhoneNumber,
                    order.OrderItems.ToList(),
                    ct);
                order.ApplyPromotion(promotion.PromotionId, promotion.DiscountAmount);
                if (request.Provider == PaymentProvider.CashOnDelivery)
                    CashOnDeliveryPolicy.Validate(order);
                unitOfWork.Order.Create(order);
                return true;
            }, cancellationToken);
        }
        else
        {
            await unitOfWork.ExecuteInTransactionAsync(_ =>
            {
                if (request.Provider == PaymentProvider.CashOnDelivery)
                    CashOnDeliveryPolicy.Validate(order);
                unitOfWork.Order.Create(order);
                return Task.CompletedTask;
            }, cancellationToken);
        }

        return await InitiatePaymentAsync(order, request, OrderStatus.Cancelled, cancellationToken);
    }

    private async Task<CheckoutResponse> InitiatePaymentAsync(
        Order order,
        CheckoutRequest request,
        OrderStatus statusAfterFailedInitiation,
        CancellationToken cancellationToken)
    {
        PaymentInitiationResponse payment;
        try
        {
            payment = await paymentGatewayService.InitiatePaymentAsync(
                order.Id,
                request.Provider,
                request.AppChannel,
                request.PaymentMethodId,
                request.SavePaymentMethod,
                cancellationToken);
        }
        catch
        {
            await SetOrderStatusAfterFailedInitiationAsync(order, statusAfterFailedInitiation, cancellationToken);
            throw;
        }

        if (payment.Status == PaymentStatus.Failed)
        {
            await SetOrderStatusAfterFailedInitiationAsync(order, statusAfterFailedInitiation, cancellationToken);
            throw new PaymentInitiationException(
                payment.Provider,
                payment.Error ?? "The payment provider could not initiate the payment.",
                payment.ProviderStatusCode,
                payment.ProviderErrorCode);
        }

        // Cash initiation already commits the pending order under its lock. A later write
        // here could overwrite a delivery confirmation that completed in the meantime.
        if (payment.Provider != PaymentProvider.CashOnDelivery)
        {
            await unitOfWork.ExecuteInTransactionAsync(_ =>
            {
                // Token charges may complete synchronously and PaymentGatewayService may already have
                // confirmed/dispatched the order. Do not regress it back to Pending.
                if (payment.Status == PaymentStatus.Pending)
                    order.Status = OrderStatus.Pending;
                order.UpdatedAt = DateTime.UtcNow;
                unitOfWork.Order.Update(order);
                return Task.CompletedTask;
            }, cancellationToken);
        }

        return new CheckoutResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentId = payment.PaymentId,
            TokenizationId = payment.TokenizationId,
            RedirectUrl = payment.RedirectUrl,
            PaymentStatus = payment.Status,
            Provider = payment.Provider
        };
    }

    private async Task SetOrderStatusAfterFailedInitiationAsync(
        Order order,
        OrderStatus status,
        CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteWithTransactionLockAsync(order.Id, async ct =>
        {
            var current = await unitOfWork.Order
                .FindByCondition(candidate => candidate.Id == order.Id, trackChanges: false)
                .Select(candidate => new { candidate.Status, candidate.PaymentId })
                .SingleAsync(ct);
            if (current.Status != OrderStatus.Pending || current.PaymentId.HasValue)
                return false;

            order.Status = status;
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return true;
        }, cancellationToken);
    }

    public async Task<PromotionPreviewResponse> PreviewPromotionAsync(
        PromotionPreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        var order = await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId && o.Status == OrderStatus.Draft, trackChanges: false)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Include(o => o.OrderItems.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The cart is empty.");

        if (order.OrderItems.Count == 0)
            throw new InvalidOperationException("The cart is empty.");

        if (order.OfferId.HasValue)
            throw new InvalidOperationException("Promo codes cannot be combined with an offer.");

        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new InvalidOperationException("The current user was not found.");
        var promotion = await promotionService.EvaluateAsync(
            request.PromoCode,
            userId,
            user.PhoneNumber,
            order.OrderItems.ToList(),
            cancellationToken);

        var subtotal = order.OrderItems.Sum(i => i.Subtotal);
        var existingDiscount = order.OrderItems.Sum(i => i.DiscountAmount);
        var tax = order.OrderItems.Sum(i => i.TaxAmount);

        return new PromotionPreviewResponse
        {
            PromotionId = promotion.PromotionId,
            PromoCode = promotion.PromoCode,
            Subtotal = subtotal,
            ExistingDiscountAmount = existingDiscount,
            PromotionDiscountAmount = promotion.DiscountAmount,
            TaxAmount = tax,
            TotalAmount = Math.Max(0, subtotal - existingDiscount - promotion.DiscountAmount + tax)
        };
    }

    private async Task EnsureProductReservationsAsync(Order order, CancellationToken cancellationToken)
    {
        foreach (var item in order.OrderItems)
        {
            var unavailableReason = OfferAvailability.GetProductUnavailableReason(item.Product);
            if (unavailableReason is not null)
                throw new CartException(
                    order.OfferId.HasValue
                        ? $"The offer cannot be checked out because product '{item.ProductId}' is unavailable: {unavailableReason}."
                        : $"Product '{item.ProductId}' is unavailable because {unavailableReason}.",
                    StatusCodes.Status409Conflict);

            if (reservationService.RequiresProviderReservation(item.Product))
            {
                var missing = Math.Max(0, item.Quantity - item.ProviderReservationIds.Count);
                if (missing == 0)
                    continue;

                var reservations = await reservationService.ReserveAsync(item.Product, missing, cancellationToken);
                item.AddProviderReservations(reservations);
                continue;
            }

            // LikeCard and non-card products have no provider hold endpoint. Re-check them as
            // close to payment initiation as possible so an unavailable item never checks out.
            await reservationService.ReserveAsync(item.Product, 1, cancellationToken);
        }
    }

    private static void EnsureProductCanBeCheckedOut(Product product, int quantity)
    {
        var unavailableReason = OfferAvailability.GetProductUnavailableReason(product);
        if (unavailableReason is not null)
            throw new CartException(
                $"Product '{product.Id}' is unavailable because {unavailableReason}.",
                StatusCodes.Status409Conflict);

        if (quantity <= 0)
            throw new CartException("Quantity must be greater than zero.", StatusCodes.Status400BadRequest);

        if (product.CartLimit > 0 && quantity > product.CartLimit)
            throw new CartException(
                $"The maximum quantity allowed for product '{product.Id}' is {product.CartLimit:0.##}.",
                StatusCodes.Status400BadRequest);
    }

    private static void ApplyDeliveryInformation(Order order, DeliveryInformationRequest deliveryInformation)
    {
        var preferredDeliveryTime = deliveryInformation.PreferredDeliveryTime
            ?? throw new InvalidOperationException("Preferred delivery time is required.");

        order.RecipientName = deliveryInformation.RecipientName.Trim();
        order.PhoneNumber = deliveryInformation.PhoneNumber.Trim();
        order.AdditionalPhoneNumber = NormalizeOptionalText(deliveryInformation.AdditionalPhoneNumber);
        order.PreferredDeliveryTime = preferredDeliveryTime;
        order.Note = NormalizeOptionalText(deliveryInformation.Note);
    }

    private async Task EnsureOfferIsAvailableAsync(Order order, CancellationToken cancellationToken)
    {
        if (order.OfferId is not { } offerId)
            return;

        var offer = await unitOfWork.Offer
            .FindByCondition(o => o.Id == offerId, trackChanges: false)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Include(o => o.Items.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken);

        if (offer is null)
            throw new CartException(
                "The offer attached to this cart was deleted and can no longer be checked out.",
                StatusCodes.Status409Conflict);

        var unavailableReason = OfferAvailability.GetOfferUnavailableReason(offer, DateTime.UtcNow);
        if (unavailableReason is not null)
            throw new CartException(
                $"The offer cannot be checked out because {unavailableReason}.",
                StatusCodes.Status409Conflict);
    }

    private static bool HasValidDeliveryInformation(Order order)
        => !string.IsNullOrWhiteSpace(order.RecipientName) &&
           IraqiPhoneNumber.Normalize(order.PhoneNumber) is not null &&
           (string.IsNullOrWhiteSpace(order.AdditionalPhoneNumber) ||
            IraqiPhoneNumber.Normalize(order.AdditionalPhoneNumber) is not null) &&
           order.PreferredDeliveryTime.HasValue;

    private static string? NormalizeOptionalText(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
