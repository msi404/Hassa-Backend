using System.Text.Json;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Services.Auth;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.BeinConnect;

public sealed class BeinConnectService(
    IBeinConnectClient client,
    IUnitOfWork unitOfWork,
    IOTPServices otpService,
    BeinPhoneVerificationService phoneVerification,
    ILogger<BeinConnectService> logger) : IBeinConnectService
{
    public async Task<IReadOnlyList<BeinConnectSubscriptionDTO>> GetUnclaimedSubscriptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        return await unitOfWork.BeinConnectSubscription
            .FindByCondition(subscription =>
                subscription.UserId == userId && !subscription.IsClaimed &&
                subscription.OrderItem.Order.UserId == userId &&
                subscription.OrderItem.Order.PaymentStatus == PaymentStatus.Paid &&
                subscription.OrderItem.Order.Status != OrderStatus.Cancelled &&
                subscription.OrderItem.Order.Status != OrderStatus.Rejected &&
                subscription.OrderItem.Order.Status != OrderStatus.Refunded &&
                // This column is jsonb. Absence is SQL NULL; an empty-text comparison is invalid JSON.
                subscription.OrderItem.BeinSubscriptionJson == null,
                trackChanges: false)
            .OrderByDescending(subscription => subscription.CreatedAt)
            .ThenBy(subscription => subscription.Id)
            .Select(subscription => new BeinConnectSubscriptionDTO
            {
                Id = subscription.Id,
                CreatedAt = subscription.CreatedAt,
                UpdatedAt = subscription.UpdatedAt,
                OrderItemId = subscription.OrderItemId,
                OrderItemName = subscription.OrderItem.Name,
                UserId = subscription.UserId,
                ProvinceId = subscription.ProvinceId,
                IsClaimed = subscription.IsClaimed,
                ClientName = subscription.User.FullName,
                PhoneNumber = subscription.PhoneNumber,
                FirstName = subscription.FirstName,
                LastName = subscription.LastName
            })
            .ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
        CancellationToken cancellationToken = default)
        => client.GetProvincesAsync(cancellationToken);

    public Task<BeinOtpVerificationResult> VerifySubscriptionOtpAsync(
        Guid orderItemId,
        BeinOtpVerificationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        return unitOfWork.ExecuteWithTransactionLockAsync(orderItemId, async ct =>
        {
            var item = await GetEligibleItemAsync(userId, orderItemId, ct);
            if (item.BeinConnectSubscription!.IsClaimed || !string.IsNullOrWhiteSpace(item.BeinSubscriptionJson))
                throw new InvalidOperationException("This BeIN subscription is already activated.");

            var phone = IraqiPhoneNumber.Normalize(request.Phone)
                ?? throw new InvalidOperationException("A valid Iraqi mobile phone number is required.");
            await VerifyPhoneOtpAsync(phone, request.OtpCode);
            return phoneVerification.Create(userId, orderItemId, phone);
        }, cancellationToken);
    }

    public Task<BeinSubscriptionUpdateResult> UpdateSubscriptionAsync(
        Guid orderItemId,
        BeinSubscriptionUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        return unitOfWork.ExecuteWithTransactionLockAsync(
            orderItemId,
            transactionCancellationToken => ActivateCoreAsync(
                userId,
                orderItemId,
                request,
                transactionCancellationToken),
            cancellationToken);
    }

    private async Task<BeinSubscriptionUpdateResult> ActivateCoreAsync(
        Guid userId,
        Guid orderItemId,
        BeinSubscriptionUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var item = await GetEligibleItemAsync(userId, orderItemId, cancellationToken);
        var record = item.BeinConnectSubscription!;

        if (record.IsClaimed)
            return ToDto(record, item.Name);

        // Honor historical activations without issuing a second subscription at the provider.
        if (!string.IsNullOrWhiteSpace(item.BeinSubscriptionJson))
        {
            try
            {
                using var existingDocument = JsonDocument.Parse(item.BeinSubscriptionJson);
                record.IsClaimed = true;
                record.UpdatedAt = DateTime.UtcNow;
                unitOfWork.BeinConnectSubscription.Update(record);
                return ToDto(record, item.Name);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Stored BeIN subscription is invalid for order item {OrderItemId}.", item.Id);
                throw InvalidStoredSubscription(item.Id);
            }
        }

        var planId = item.Product.PremiumPlanId?.Trim();
        if (string.IsNullOrWhiteSpace(planId))
            throw new InvalidOperationException("A BeIN plan ID is not configured for this product.");

        var normalizedPhone = IraqiPhoneNumber.Normalize(request.Phone);
        if (normalizedPhone is null)
            throw new InvalidOperationException("A valid Iraqi mobile phone number is required.");

        var firstName = request.FirstName?.Trim() ?? string.Empty;
        var lastName = request.LastName?.Trim() ?? string.Empty;
        if (firstName.Length is 0 or > 100 || lastName.Length is 0 or > 100)
            throw new InvalidOperationException("First name and last name must contain between 1 and 100 characters.");

        if (request.ProvinceId < 1)
            throw new InvalidOperationException("A valid province is required.");

        if (normalizedPhone != IraqiPhoneNumber.Normalize(item.Order.User.PhoneNumber))
        {
            if (!string.IsNullOrWhiteSpace(request.VerificationToken))
            {
                phoneVerification.Validate(request.VerificationToken, userId, orderItemId, normalizedPhone);
            }
            else if (string.IsNullOrWhiteSpace(request.OtpCode))
            {
                var sent = await otpService.GenerateAndSendOtpAsync(
                    normalizedPhone, request.OtpChannel, cancellationToken);
                if (!sent.IsSuccess)
                    throw new BeinOtpException(sent.Message ?? "Unable to send verification code.", sent.StateCode);

                // No submitted customer fields are persisted until phone verification succeeds.
                return ToDto(record, item.Name, requiresOtp: true);
            }
            else
            {
                // Existing clients can still supply the code directly with the activation form.
                await VerifyPhoneOtpAsync(normalizedPhone, request.OtpCode);
            }
        }

        var clientName = item.Order.User.FullName;

        var providerSubscription = await client.CreateSubscriptionAsync(
            planId,
            clientName,
            firstName,
            lastName,
            $"+{normalizedPhone}",
            request.ProvinceId,
            cancellationToken);

        record.FirstName = firstName;
        record.LastName = lastName;
        record.PhoneNumber = normalizedPhone;
        record.ProvinceId = request.ProvinceId;
        record.IsClaimed = true;
        record.UpdatedAt = DateTime.UtcNow;

        // Keep the legacy column synchronized while existing clients still consume it through
        // fulfillment card DTOs. The new record is the auditable source of truth.
        item.BeinSubscriptionJson = providerSubscription.GetRawText();
        item.BeinConnectSubscription = record;
        item.UpdatedAt = DateTime.UtcNow;

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.BeinConnectSubscription.Update(record);
            unitOfWork.OrderItem.Update(item);
            return Task.CompletedTask;
        }, cancellationToken);

        logger.LogInformation(
            "Activated BeIN Connect for order item {OrderItemId} and user {UserId}.",
            item.Id,
            userId);

        return ToDto(record, item.Name);
    }

    private async Task VerifyPhoneOtpAsync(string phone, string code)
    {
        if (code is null || code.Length != 6 || code.Any(character => character is < '0' or > '9'))
            throw new BeinOtpException("A six-digit verification code is required.", StatusCodes.Status400BadRequest);

        var verification = await otpService.VerifyOtpAsync(phone, code);
        if (!verification.IsSuccess || !verification.Data)
            throw new BeinOtpException(
                verification.Message ?? "Phone verification failed.",
                verification.IsSuccess ? StatusCodes.Status400BadRequest : verification.StateCode);
    }

    private async Task<OrderItem> GetEligibleItemAsync(
        Guid userId, Guid orderItemId, CancellationToken cancellationToken)
    {
        var item = await unitOfWork.OrderItem
            .FindByCondition(candidate => candidate.Id == orderItemId, trackChanges: true)
            .Include(candidate => candidate.Order)
                .ThenInclude(order => order.User)
            .Include(candidate => candidate.Product)
            .Include(candidate => candidate.BeinConnectSubscription)
                .ThenInclude(subscription => subscription!.User)
            .FirstOrDefaultAsync(cancellationToken);

        // Use the same response for a missing item and another user's item so ownership cannot
        // be discovered by probing order-item IDs.
        if (item is null || item.Order.UserId != userId)
            throw new ResourceNotFoundException("Order item was not found.");

        var isBeinEligibleProduct =
            (item.Product.ProductType == ProductType.CardPremium && item.Product.IsSubscription) ||
            item.Product.ProductType == ProductType.DevicePremium;
        if (!isBeinEligibleProduct)
            throw new InvalidOperationException(
                "This order item is not configured as a BeIN Connect subscription product.");

        if (item.Quantity != 1)
            throw new InvalidOperationException(
                "BeIN activation requires exactly one unit per order item.");

        if (item.Order.PaymentStatus != PaymentStatus.Paid ||
            item.Order.Status is OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Refunded)
            throw new InvalidOperationException("BeIN activation requires a completed payment.");

        // Payment creates the pending record. The customer can only complete that record.
        var record = item.BeinConnectSubscription
            ?? throw new InvalidOperationException(
                "The pending BeIN subscription was not found. Confirm the payment before activation.");
        if (record.UserId != userId)
            throw new ResourceNotFoundException("Order item was not found.");

        return item;
    }

    private static InvalidOperationException InvalidStoredSubscription(Guid orderItemId)
        => new(
            $"The stored BeIN activation data for order item '{orderItemId}' is invalid. " +
            "Contact support.");

    private static BeinSubscriptionUpdateResult ToDto(
        BeinConnectSubscription record, string orderItemName, bool requiresOtp = false)
        => new()
        {
            RequiresOtp = requiresOtp,
            Id = record.Id,
            CreatedAt = record.CreatedAt,
            UpdatedAt = record.UpdatedAt,
            OrderItemId = record.OrderItemId,
            OrderItemName = orderItemName,
            UserId = record.UserId,
            ProvinceId = record.ProvinceId,
            IsClaimed = record.IsClaimed,
            ClientName = record.ClientName,
            PhoneNumber = record.PhoneNumber,
            FirstName = record.FirstName,
            LastName = record.LastName,
        };

}
