using System.Text.Json;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.BeinConnect;

public sealed class BeinConnectService(
    IBeinConnectClient client,
    IUnitOfWork unitOfWork,
    ILogger<BeinConnectService> logger) : IBeinConnectService
{
    public Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
        CancellationToken cancellationToken = default)
        => client.GetProvincesAsync(cancellationToken);

    public Task<BeinActivationResult> ActivateAsync(
        BeinActivationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        // Serialize concurrent activation attempts for the same order item behind a
        // transaction-scoped advisory lock, so the "already activated" guard below always
        // observes a committed result from any racing request instead of a stale read.
        return unitOfWork.ExecuteWithTransactionLockAsync(
            request.OrderItemId,
            transactionCancellationToken => ActivateCoreAsync(
                userId,
                request,
                transactionCancellationToken),
            cancellationToken);
    }

    private async Task<BeinActivationResult> ActivateCoreAsync(
        Guid userId,
        BeinActivationRequest request,
        CancellationToken cancellationToken)
    {
        var item = await unitOfWork.OrderItem
            .FindByCondition(candidate => candidate.Id == request.OrderItemId, trackChanges: true)
            .Include(candidate => candidate.Order)
            .Include(candidate => candidate.Product)
            .FirstOrDefaultAsync(cancellationToken);

        // Deliberately use the same response for a missing item and another user's item.
        if (item is null || item.Order.UserId != userId)
            throw new ResourceNotFoundException("Order item was not found.");

        if (item.Product.ProductType != ProductType.CardPremium ||  item.Product.ProductType == ProductType.Device)
            throw new InvalidOperationException(
                "BeIN activation is only available for card-premium items.");

        if (item.Quantity != 1)
            throw new InvalidOperationException(
                "BeIN activation requires exactly one unit per order item.");

        var existingSubscription = await unitOfWork.BeinConnectSubscription
            .FindByCondition(s => s.OrderItemId == item.Id, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingSubscription is not null)
        {
            try
            {
                using var existingDocument = JsonDocument.Parse(existingSubscription.SubscriptionResponseJson);
                return new BeinActivationResult
                {
                    AlreadyActivated = true,
                    Subscription = existingDocument.RootElement.Clone()
                };
            }
            catch (JsonException ex)
            {
                logger.LogError(ex,
                    "Stored BeIN subscription is invalid for order item {OrderItemId}.",
                    item.Id);
                throw new InvalidOperationException(
                    "The stored BeIN activation data is invalid. Contact support.");
            }
        }

        var issuedUnits = await unitOfWork.CardIssuance
            .FindByCondition(
                issuance => issuance.OrderItemId == item.Id &&
                            issuance.Status == CardIssuanceStatus.Issued,
                trackChanges: false)
            .CountAsync(cancellationToken);

        if (issuedUnits < item.Quantity)
            throw new InvalidOperationException(
                "BeIN activation is only available after the item is fulfilled.");

        var planId = string.IsNullOrWhiteSpace(item.Product.PremiumPlanId)
            ? request.PlanId?.Trim()
            : item.Product.PremiumPlanId.Trim();
        if (string.IsNullOrWhiteSpace(planId))
            throw new InvalidOperationException(
                "A BeIN plan ID is not configured for this product.");

        var normalizedPhone = IraqiPhoneNumber.Normalize(request.Phone);
        if (normalizedPhone is null)
            throw new InvalidOperationException("A valid Iraqi mobile phone number is required.");

        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        if (firstName.Length == 0 || lastName.Length == 0)
            throw new InvalidOperationException("First name and last name are required.");

        var clientName = string.IsNullOrWhiteSpace(request.ClientName)
            ? $"{firstName} {lastName}"
            : request.ClientName.Trim();

        var subscription = await client.CreateSubscriptionAsync(
            planId,
            clientName,
            firstName,
            lastName,
            $"+{normalizedPhone}",
            request.ProvinceId,
            cancellationToken);

        var subscriptionRecord = new BeinConnectSubscription
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            OrderItemId = item.Id,
            UserId = userId,
            PlanId = planId,
            ClientName = clientName,
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = normalizedPhone,
            ProvinceId = request.ProvinceId,
            SubscriptionResponseJson = subscription.GetRawText()
        };

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.BeinConnectSubscription.Create(subscriptionRecord);
            return Task.CompletedTask;
        }, cancellationToken);

        logger.LogInformation(
            "Activated BeIN Connect for order item {OrderItemId} and user {UserId}.",
            item.Id,
            userId);

        return new BeinActivationResult
        {
            AlreadyActivated = false,
            Subscription = subscription
        };
    }
}
