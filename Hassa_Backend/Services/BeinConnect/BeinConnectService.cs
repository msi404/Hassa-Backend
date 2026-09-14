using System.Text.Json;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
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

    public async Task<BeinActivationResult> ActivateAsync(
        BeinActivationRequest request,
        CancellationToken cancellationToken = default)
    {
        var outcome = await ExecuteActivationAsync(request, cancellationToken);
        return new BeinActivationResult
        {
            AlreadyActivated = outcome.AlreadyActivated,
            Subscription = outcome.ProviderSubscription
        };
    }

    public async Task<BeinConnectSubscriptionDTO> UpdateSubscriptionAsync(
        Guid orderItemId,
        BeinSubscriptionUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var outcome = await ExecuteActivationAsync(new BeinActivationRequest
        {
            OrderItemId = orderItemId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            Phone = request.Phone,
            ProvinceId = request.ProvinceId
        }, cancellationToken);

        return ToDto(outcome.Record);
    }

    private Task<ActivationOutcome> ExecuteActivationAsync(
        BeinActivationRequest request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        return unitOfWork.ExecuteWithTransactionLockAsync(
            request.OrderItemId,
            transactionCancellationToken => ActivateCoreAsync(
                userId,
                request,
                transactionCancellationToken),
            cancellationToken);
    }

    private async Task<ActivationOutcome> ActivateCoreAsync(
        Guid userId,
        BeinActivationRequest request,
        CancellationToken cancellationToken)
    {
        var item = await unitOfWork.OrderItem
            .FindByCondition(candidate => candidate.Id == request.OrderItemId, trackChanges: true)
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

        var record = item.BeinConnectSubscription;
        var existingSubscriptionJson = item.BeinSubscriptionJson;
        if (record?.IsClaimed == true || !string.IsNullOrWhiteSpace(existingSubscriptionJson))
        {
            if (string.IsNullOrWhiteSpace(existingSubscriptionJson))
                throw InvalidStoredSubscription(item.Id);

            try
            {
                using var existingDocument = JsonDocument.Parse(existingSubscriptionJson);

                if (record is null)
                {
                    record = CreateRecord(item.Id, userId, item.Order.User);
                    PopulateClaimedRecordFromLegacy(record);
                    unitOfWork.BeinConnectSubscription.Create(record);
                    item.BeinConnectSubscription = record;
                }
                else if (!record.IsClaimed)
                {
                    PopulateClaimedRecordFromLegacy(record);
                    record.UpdatedAt = DateTime.UtcNow;
                    unitOfWork.BeinConnectSubscription.Update(record);
                }

                return new ActivationOutcome(
                    record,
                    existingDocument.RootElement.Clone(),
                    AlreadyActivated: true);
            }
            catch (JsonException ex)
            {
                logger.LogError(
                    ex,
                    "Stored BeIN subscription is invalid for order item {OrderItemId}.",
                    item.Id);
                throw InvalidStoredSubscription(item.Id);
            }
        }

        if (item.Product.ProductType == ProductType.DevicePremium)
        {
            // Devices never get a CardIssuance row (see FulfillmentService.IsProviderCardItem) -
            // dispatch to the courier is the fulfillment signal, and FulfillmentService only
            // creates this placeholder once that dispatch has happened.
            if (record is null)
                throw new InvalidOperationException(
                    "BeIN activation is only available after the item is fulfilled.");
        }
        else
        {
            var issuedUnits = await unitOfWork.CardIssuance
                .FindByCondition(
                    issuance => issuance.OrderItemId == item.Id &&
                                issuance.Status == CardIssuanceStatus.Issued,
                    trackChanges: false)
                .CountAsync(cancellationToken);

            if (issuedUnits < item.Quantity)
                throw new InvalidOperationException(
                    "BeIN activation is only available after the item is fulfilled.");
        }

        var planId = ResolvePlanId(item.Product.PremiumPlanId, request.PlanId);

        var normalizedPhone = IraqiPhoneNumber.Normalize(request.Phone);
        if (normalizedPhone is null)
            throw new InvalidOperationException("A valid Iraqi mobile phone number is required.");

        var firstName = request.FirstName.Trim();
        var lastName = request.LastName.Trim();
        if (firstName.Length == 0 || lastName.Length == 0)
            throw new InvalidOperationException("First name and last name are required.");

        var clientName = !string.IsNullOrWhiteSpace(record?.ClientName)
            ? record.ClientName
            : string.IsNullOrWhiteSpace(request.ClientName)
                ? $"{firstName} {lastName}"
                : request.ClientName.Trim();

        var providerSubscription = await client.CreateSubscriptionAsync(
            planId,
            clientName,
            firstName,
            lastName,
            $"+{normalizedPhone}",
            request.ProvinceId,
            cancellationToken);

        var isNewRecord = record is null;
        record ??= CreateRecord(item.Id, userId, item.Order.User);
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
            if (isNewRecord)
                unitOfWork.BeinConnectSubscription.Create(record);
            else
                unitOfWork.BeinConnectSubscription.Update(record);
            unitOfWork.OrderItem.Update(item);
            return Task.CompletedTask;
        }, cancellationToken);

        logger.LogInformation(
            "Activated BeIN Connect for order item {OrderItemId} and user {UserId}.",
            item.Id,
            userId);

        return new ActivationOutcome(record, providerSubscription, AlreadyActivated: false);
    }

    private static BeinConnectSubscription CreateRecord(
        Guid orderItemId,
        Guid userId,
        User user)
        => new()
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            OrderItemId = orderItemId,
            UserId = userId,
            User = user
        };

    private static void PopulateClaimedRecordFromLegacy(BeinConnectSubscription record)
    {
        record.IsClaimed = true;
    }

    private static string ResolvePlanId(string? productPlanId, string? fallbackPlanId)
    {
        var planId = string.IsNullOrWhiteSpace(productPlanId)
            ? fallbackPlanId?.Trim()
            : productPlanId.Trim();
        return string.IsNullOrWhiteSpace(planId)
            ? throw new InvalidOperationException(
                "A BeIN plan ID is not configured for this product.")
            : planId;
    }

    private static InvalidOperationException InvalidStoredSubscription(Guid orderItemId)
        => new(
            $"The stored BeIN activation data for order item '{orderItemId}' is invalid. " +
            "Contact support.");

    private static BeinConnectSubscriptionDTO ToDto(BeinConnectSubscription record)
        => new()
        {
            Id = record.Id,
            CreatedAt = record.CreatedAt,
            UpdatedAt = record.UpdatedAt,
            OrderItemId = record.OrderItemId,
            UserId = record.UserId,
            ProvinceId = record.ProvinceId,
            IsClaimed = record.IsClaimed,
            ClientName = record.ClientName,
            PhoneNumber = record.PhoneNumber,
            FirstName = record.FirstName,
            LastName = record.LastName,
        };

    private sealed record ActivationOutcome(
        BeinConnectSubscription Record,
        JsonElement ProviderSubscription,
        bool AlreadyActivated);
}
