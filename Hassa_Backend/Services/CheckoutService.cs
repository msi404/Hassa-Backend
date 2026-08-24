using Hassa_Backend.Exceptions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Entities.Core;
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

        var order = await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId && o.Status == OrderStatus.Draft, trackChanges: true)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Include(o => o.OrderItems.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The cart is empty.");

        if (order.OrderItems.Count == 0)
            throw new InvalidOperationException("The cart is empty.");

        var preferredDeliveryTime = request.PreferredDeliveryTime
            ?? throw new InvalidOperationException("Preferred delivery time is required.");

        order.RecipientName = request.RecipientName.Trim();
        order.PhoneNumber = request.PhoneNumber.Trim();
        order.AdditionalPhoneNumber = NormalizeOptionalText(request.AdditionalPhoneNumber);
        order.PreferredDeliveryTime = preferredDeliveryTime;
        order.Note = NormalizeOptionalText(request.Note);
        order.UpdatedAt = DateTime.UtcNow;

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        return new DeliveryInformationResponse
        {
            RecipientName = order.RecipientName,
            PhoneNumber = order.PhoneNumber,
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

        var order = await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId && o.Status == OrderStatus.Draft, trackChanges: true)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Include(o => o.OrderItems.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The cart is empty.");

        if (order.OrderItems.Count == 0)
            throw new InvalidOperationException("The cart is empty.");

        await EnsureOfferIsAvailableAsync(order, cancellationToken);

        var requiresDeliveryAddress = deliveryDispatchService.RequiresDispatch(order);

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
                cancellationToken);
        }

        await EnsureCartReservationsAsync(order, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            if (string.IsNullOrWhiteSpace(order.OrderNumber))
                order.OrderNumber = Order.GenerateNumber();
            order.Comments = request.Comments ?? order.Comments;
            order.DeliveryAddressId = request.DeliveryAddressId;
            order.UpdatedAt = DateTime.UtcNow;
            if (promotion is null)
                order.ClearPromotion();
            else
                order.ApplyPromotion(promotion.PromotionId, promotion.DiscountAmount);
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        var payment = await paymentGatewayService.InitiatePaymentAsync(
            order.Id,
            request.Provider,
            request.AppChannel,
            request.PaymentMethodId,
            request.SavePaymentMethod,
            cancellationToken);

        // Keep the order as a draft when the gateway declines registration so the
        // customer can correct the issue and retry checkout without a new cart.
        if (payment.Status == PaymentStatus.Failed)
            throw new PaymentInitiationException(
                payment.Provider,
                payment.Error ?? "The payment provider could not initiate the payment.",
                payment.ProviderStatusCode,
                payment.ProviderErrorCode);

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

        return new CheckoutResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentId = payment.PaymentId,
            TokenizationId = payment.TokenizationId,
            RedirectUrl = payment.RedirectUrl,
            PaymentStatus = payment.Status
        };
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

    private async Task EnsureCartReservationsAsync(Order order, CancellationToken cancellationToken)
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
