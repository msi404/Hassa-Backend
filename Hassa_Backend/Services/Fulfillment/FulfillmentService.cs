using Hassa_Backend.Helpers;
using Hassa_Backend.Extensions;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.DTOs.Dashboard;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.BeinConnect;
using Hassa_Backend.Services.LikeCard;
using Hassa_Backend.Services.Payments;
using Hassa_Backend.Services.Deliveries;
using Mapster;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Fulfillment;

public sealed class FulfillmentService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayService paymentGatewayService,
    ILikeCardService likeCardService,
    ICardsService cardsService,
    ICartReservationService reservationService,
    IDeliveryDispatchService deliveryDispatchService,
    IDataProtectionProvider dataProtectionProvider,
    ILogger<FulfillmentService> logger) : IFulfillmentService
{
    private const int MaxSerialPolls = 5;
    private const string ProtectedSerialPrefix = "hassa-dp:v1:";
    private static readonly TimeSpan PollDelay = TimeSpan.FromSeconds(1);
    private readonly IDataProtector serialProtector = dataProtectionProvider.CreateProtector(
        "Hassa_Backend.CardIssuance.Serial.v1");

    public async Task<FulfillmentResponse> ConfirmAndFulfillAsync(
        Guid paymentId,
        string? zainCashToken = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(zainCashToken))
        {
            var tokenPaymentId = await paymentGatewayService.ResolveCallbackPaymentIdAsync(
                PaymentProvider.ZainCash,
                new PaymentCallbackData { Query = new Dictionary<string, string> { ["token"] = zainCashToken } },
                cancellationToken);

            // A stored paymentId is only a hint; the signed token is authoritative and must agree.
            if (paymentId != Guid.Empty && paymentId != tokenPaymentId)
                throw new InvalidOperationException("Payment was not found.");

            paymentId = tokenPaymentId;
        }

        var currentUserId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        // The confirm request carries the gateway reference. Resolve it once, then use the
        // local payment and order ids to serialize fulfillment with callbacks and cart retries.
        // Ownership is part of the lookup (L-05): another user's payment reads as missing and is
        // rejected before any lock on their order is taken.
        var paymentIdStr = paymentId.ToString();
        var paymentIdentity = await unitOfWork.Payment
            .FindByCondition(
                payment => (payment.ProviderReference == paymentIdStr || payment.Id == paymentId)
                    && payment.Order.UserId == currentUserId,
                trackChanges: false)
            .Select(payment => new { payment.Id, payment.OrderId })
            .FirstOrDefaultAsync(cancellationToken);

        if (paymentIdentity is null)
            throw new InvalidOperationException("Payment was not found.");

        // Validated eligibility and, for cash orders, the courier dispatch itself commit here as
        // one short transaction. A courier dispatch must never share a transaction with the
        // longer card-issuance phase below - if that later phase failed and rolled back, a
        // dispatch that already happened for real at the courier would be silently repeated on
        // the next confirm retry.
        var (localPaymentId, orderId, cashResponse) = await unitOfWork.ExecuteWithTransactionLockAsync(
            new[] { paymentIdentity.Id, paymentIdentity.OrderId },
            ct => ValidateAndDispatchCashAsync(paymentIdentity.Id, ct),
            cancellationToken);

        if (cashResponse is not null)
            return cashResponse;

        // Payment verification and, if paid, the order-paid transition plus online dispatch are
        // all handled inside paymentGatewayService's own short, self-committing transaction.
        // Calling it unwrapped (instead of nesting it in a lock of our own) lets that commit
        // durably before card issuance - a separate phase with several more provider calls -
        // even begins, for the same reason as the cash dispatch above.
        var verification = await paymentGatewayService.VerifyPaymentAsync(localPaymentId, cancellationToken);

        if (verification.Status != PaymentStatus.Paid)
            return await BuildNotCompletedResponseAsync(localPaymentId, verification, cancellationToken);

        return await unitOfWork.ExecuteWithTransactionLockAsync(
            orderId,
            ct => FulfillPaidOrderAsync(localPaymentId, ct),
            cancellationToken);
    }

    private async Task<(Guid PaymentId, Guid OrderId, FulfillmentResponse? CashResponse)> ValidateAndDispatchCashAsync(
        Guid localPaymentId,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Id == localPaymentId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Payment was not found.");

        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: true)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.BeinConnectSubscription)
            .Include(o => o.Delivery)
            .Include(o => o.Payment)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The order for this payment was not found.");

        // Same answer as a missing payment, so confirm can't be used to probe other users'
        // payment ids (M-30).
        if (order.UserId != userId)
            throw new InvalidOperationException("Payment was not found.");

        if (order.PaymentId != payment.Id)
            throw new InvalidOperationException("This payment is no longer the current order payment.");

        if (payment.Provider != PaymentProvider.CashOnDelivery)
            return (payment.Id, order.Id, null);

        if (order.Status is OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Refunded ||
            order.Delivery?.Status == DeliveryStatus.Failed ||
            payment.PaymentStatus is PaymentStatus.Failed or PaymentStatus.Refunded)
            throw new InvalidOperationException("This cash order is no longer eligible for dispatch.");
        CashOnDeliveryPolicy.Validate(order);
        if (payment.Amount != order.TotalAmount)
            throw new InvalidOperationException("Cash payment amount does not match the order total.");

        // The BeIN placeholder for a device is created once the order is actually paid, not
        // once it's merely dispatched - for cash-on-delivery that's when the courier's cash is
        // recorded (see CashCollectionService.RecordAsync), which is still pending here.
        //
        // Cash orders are never dispatched to Boxy from this customer-facing confirm call - a
        // call-center agent must manually reach the customer first, then move the order to
        // Confirmed from the dashboard, which is what actually triggers dispatch (see
        // OrderService.ApplyFieldUpdateAsync's cashPending handling). This call only settles the
        // order into Processing so it shows up for that manual review.
        if (order.Status is OrderStatus.Draft or OrderStatus.Pending)
        {
            order.Status = OrderStatus.Processing;
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
        }

        var codPlatformTypeNames = await ResolvePlatformTypeNamesAsync(
            order.OrderItems.Select(item => item.Product.PlatformId),
            cancellationToken);

        var response = new FulfillmentResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentStatus = payment.PaymentStatus,
            Fulfilled = true,
            // Devices never produce a CardIssuance row, so this is the only place a
            // cash-on-delivery device's BeIN eligibility is surfaced - once cash is collected
            // (CashCollectionService.RecordAsync), a repeat confirm call reaches here and the
            // placeholder now exists, flipping this entry's Status to Issued.
            Cards = DevicePremiumBeinItems(order)
                .Select(item => BuildDevicePremiumCardEntry(item, codPlatformTypeNames))
                .ToList()
        };

        return (payment.Id, order.Id, response);
    }

    private async Task<FulfillmentResponse> BuildNotCompletedResponseAsync(
        Guid localPaymentId,
        PaymentVerificationResult verification,
        CancellationToken cancellationToken)
    {
        // paymentGatewayService.VerifyPaymentAsync already persisted this status (and, for a
        // failure, restored the cart) in its own transaction - just reload the current state to
        // report it; nothing here needs to write anything.
        var orderId = await unitOfWork.Payment
            .FindByCondition(p => p.Id == localPaymentId, trackChanges: false)
            .Select(p => p.OrderId)
            .SingleAsync(cancellationToken);

        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The order for this payment was not found.");

        var verificationUnavailable = verification.Status == PaymentStatus.Pending
            && !string.IsNullOrWhiteSpace(verification.Error);
        var paymentExpired = verification.Status == PaymentStatus.Failed
            && verification.ErrorCode == PaymentVerificationResult.PaymentExpiredErrorCode;

        return new FulfillmentResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentStatus = verification.Status,
            Fulfilled = false,
            Error = verificationUnavailable
                ? "Payment status could not be verified. Please retry confirmation for this payment."
                : paymentExpired ? "Payment expired." : "Payment is not completed.",
            ErrorCode = verificationUnavailable
                ? FulfillmentResponse.PaymentVerificationUnavailableErrorCode
                : paymentExpired ? PaymentVerificationResult.PaymentExpiredErrorCode : null,
            CanRetry = verification.Status == PaymentStatus.Pending
        };
    }

    private async Task<FulfillmentResponse> FulfillPaidOrderAsync(
        Guid localPaymentId,
        CancellationToken cancellationToken)
    {
        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Id == localPaymentId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Payment was not found.");

        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: true)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.BeinConnectSubscription)
            .Include(o => o.Delivery)
            .Include(o => o.Payment)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The order for this payment was not found.");

        var requiresDelivery = deliveryDispatchService.RequiresDispatch(order);

        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            payment.PaymentStatus = PaymentStatus.Paid;
            payment.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Payment.Update(payment);

            order.PaymentStatus = PaymentStatus.Paid;
            if (order.Status is OrderStatus.Draft or OrderStatus.Pending)
                order.Status = OrderStatus.Processing;

            // Normally already durably dispatched by paymentGatewayService.VerifyPaymentAsync
            // above (same shouldDispatch condition, same order). Kept as a defensive fallback for
            // an order reaching here without having gone through that path.
            if (requiresDelivery && order.DeliveryId is null)
            {
                var delivery = await deliveryDispatchService.DispatchAsync(order, cancellationToken);
                order.DeliveryId = delivery.Id;
                order.Delivery = delivery;
                order.Status = delivery.Status == DeliveryStatus.Pending
                    ? OrderStatus.Processing
                    : OrderStatus.Sent;
            }
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
        }, cancellationToken);

        var (issuances, issuanceError, issuanceErrorCode) = await IssueAllCardsAsync(order, cancellationToken);

        var providerCardUnits = order.OrderItems
            .Where(IsProviderCardItem)
            .Sum(i => i.Quantity);
        var fulfilled = providerCardUnits == 0
            || issuances.Count(c => c.Status == CardIssuanceStatus.Issued) >= providerCardUnits;

        // Payment normally creates these rows. Keep confirmation able to repair historical
        // paid orders that predate creation at payment time, independently of card issuance.
        var newBeinSubscriptions = BeinConnectSubscriptionFactory.BuildMissingForPaidOrder(order);

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            foreach (var subscription in newBeinSubscriptions)
                unitOfWork.BeinConnectSubscription.Create(subscription);

            // A device needing delivery only reflects the courier's progress here when every
            // digital item in the same order has also finished issuing - otherwise a bundled card
            // that failed or is still pending would be silently hidden behind "Sent".
            order.Status = requiresDelivery
                ? !fulfilled
                    ? OrderStatus.Processing
                    : order.Delivery?.Status == DeliveryStatus.Pending
                        ? OrderStatus.Processing
                        : OrderStatus.Sent
                : fulfilled ? OrderStatus.Delivered : OrderStatus.Processing;
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        var items = order.OrderItems.ToDictionary(i => i.Id);
        var platformTypeNames = await ResolvePlatformTypeNamesAsync(
            order.OrderItems.Select(item => item.Product.PlatformId),
            cancellationToken);

        var hasFailedIssuance = issuances.Any(c => c.Status == CardIssuanceStatus.Failed);
        var hasPendingIssuance = issuances.Any(c => c.Status == CardIssuanceStatus.Pending);
        var error = fulfilled
            ? null
            : issuanceError
              ?? (hasFailedIssuance
                  ? "Some cards failed to issue. Please contact support or try confirming again."
                  : hasPendingIssuance
                      ? "Some cards are still being issued. Try confirming again shortly."
                      : "Card fulfillment did not complete.");

        return new FulfillmentResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentStatus = PaymentStatus.Paid,
            Fulfilled = fulfilled,
            Error = error,
            ErrorCode = issuanceErrorCode,
            CanRetry = issuanceErrorCode == FulfillmentResponse.LikeCardInsufficientBalanceErrorCode,
            // A DevicePremium item never produces a CardIssuance row (see IsProviderCardItem), so
            // it's never in `issuances` - append its own entry so RequiresBeinActivation/
            // BeinSubscription still reach the client for it.
            Cards = issuances.Select(c => new IssuedCardDTO
            {
                CardId = c.Id,
                OrderItemId = c.OrderItemId,
                ApiProductId = c.ApiProductId,
                ProductName = items.GetValueOrDefault(c.OrderItemId)?.Name ?? string.Empty,
                ProductType = GetPlatformType(
                    items.GetValueOrDefault(c.OrderItemId),
                    platformTypeNames),
                SerialCode = DecryptForDisplay(c),
                ValidTo = c.ValidTo,
                Status = c.Status,
                RequiresBeinActivation = RequiresBeinActivation(items.GetValueOrDefault(c.OrderItemId)),
                BeinSubscription = ReadBeinSubscription(items.GetValueOrDefault(c.OrderItemId))
            })
            .Concat(DevicePremiumBeinItems(order).Select(item => BuildDevicePremiumCardEntry(item, platformTypeNames)))
            .ToList()
        };
    }

    public async Task<IReadOnlyList<IssuedCardSummaryDTO>> GetCardsForOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await GetOwnedOrderAsync(orderId, cancellationToken);

        var issuances = await unitOfWork.CardIssuance
            .FindByCondition(c => c.OrderId == order.Id, trackChanges: false)
            .OrderByMostRecentlyChanged()
            .ToListAsync(cancellationToken);

        var items = order.OrderItems.ToDictionary(i => i.Id);
        var platformTypeNames = await ResolvePlatformTypeNamesAsync(
            order.OrderItems.Select(item => item.Product.PlatformId),
            cancellationToken);

        return issuances
            .Where(c => items.TryGetValue(c.OrderItemId, out var item)
                        && c.UnitIndex < item.Quantity)
            .Select(c => new IssuedCardSummaryDTO
        {
            CardId = c.Id,
            OrderItemId = c.OrderItemId,
            ApiProductId = c.ApiProductId,
            ProductName = items.GetValueOrDefault(c.OrderItemId)?.Name ?? string.Empty,
            ProductType = GetPlatformType(
                items.GetValueOrDefault(c.OrderItemId),
                platformTypeNames),
            ValidTo = c.ValidTo,
            Status = c.Status,
            RequiresBeinActivation = RequiresBeinActivation(items.GetValueOrDefault(c.OrderItemId)),
            BeinSubscription = ReadBeinSubscription(items.GetValueOrDefault(c.OrderItemId))
        })
        .Concat(DevicePremiumBeinItems(order).Select(item => BuildDevicePremiumCardSummaryEntry(item, platformTypeNames)))
        .ToList();
    }

    public async Task<IssuedCardDTO> RevealCardAsync(
        Guid orderId,
        Guid cardIssuanceId,
        CancellationToken cancellationToken = default)
    {
        var order = await GetOwnedOrderAsync(orderId, cancellationToken);

        var issuance = await unitOfWork.CardIssuance
            .FindByCondition(c => c.Id == cardIssuanceId && c.OrderId == order.Id, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Card was not found.");

        var item = order.OrderItems.FirstOrDefault(i => i.Id == issuance.OrderItemId);
        if (item is null || issuance.UnitIndex >= item.Quantity)
            throw new InvalidOperationException("Card was not found.");

        var platformTypeNames = await ResolvePlatformTypeNamesAsync(
            [item.Product.PlatformId],
            cancellationToken);

        return new IssuedCardDTO
        {
            CardId = issuance.Id,
            OrderItemId = issuance.OrderItemId,
            ApiProductId = issuance.ApiProductId,
            ProductName = item?.Name ?? string.Empty,
            ProductType = GetPlatformType(item, platformTypeNames),
            SerialCode = DecryptForDisplay(issuance),
            ValidTo = issuance.ValidTo,
            Status = issuance.Status,
            RequiresBeinActivation = RequiresBeinActivation(item),
            BeinSubscription = ReadBeinSubscription(item)
        };
    }

    public async Task<DashboardOrderSerialsDTO?> RevealOrderSerialsForDashboardAsync(
        Guid orderId, CancellationToken cancellationToken = default)
    {
        // The dedicated dashboard action enforces its reveal permission. Customer reveal keeps
        // using GetOwnedOrderAsync; viewing order details alone must never expose these codes.
        if (!await unitOfWork.Order.FindByCondition(o => o.Id == orderId && !o.IsDeleted, false)
                .AnyAsync(cancellationToken))
            return null;

        var rows = await unitOfWork.CardIssuance.FindByCondition(c =>
                c.OrderId == orderId && !c.IsDeleted && c.Status == CardIssuanceStatus.Issued
                && c.OrderItem.OrderId == orderId && !c.OrderItem.IsDeleted
                && c.UnitIndex >= 0 && c.UnitIndex < c.OrderItem.Quantity
                && (!string.IsNullOrWhiteSpace(c.EncryptedSerial) || !string.IsNullOrWhiteSpace(c.SerialCode)), false)
            .OrderBy(c => c.OrderItemId).ThenBy(c => c.UnitIndex).ThenBy(c => c.Id)
            .Select(c => new { Issuance = c, ProductName = c.OrderItem.Name })
            .ToListAsync(cancellationToken);

        var serials = rows.Select(row =>
        {
            var card = row.Issuance;
            var code = DecryptForDisplay(card);
            var readable = !string.IsNullOrWhiteSpace(code);
            return new DashboardOrderSerialDTO(card.Id, card.OrderItemId, card.ProductId,
                row.ProductName, card.UnitIndex, readable ? code : null, card.ValidTo,
                readable ? null : "SERIAL_UNAVAILABLE");
        }).ToList();

        logger.LogInformation("Dashboard serial reveal by user {UserId} for order {OrderId}: {Count} issued cards.",
            CurrentUser.GetUserId(), orderId, serials.Count);
        return new(orderId, serials);
    }

    private async Task<Order> GetOwnedOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        // Same "not found" message regardless of whether the order truly doesn't exist or just
        // isn't the caller's - an authenticated user shouldn't be able to tell those apart.
        return await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId && o.UserId == userId, trackChanges: false)
            .Include(o => o.OrderItems)
                .ThenInclude(item => item.Product)
            .Include(o => o.OrderItems)
                .ThenInclude(item => item.BeinConnectSubscription)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Order was not found.");
    }

    private async Task<IReadOnlyDictionary<Guid, string?>> ResolvePlatformTypeNamesAsync(
        IEnumerable<Guid> platformIds,
        CancellationToken cancellationToken)
    {
        var requestedIds = platformIds.Distinct().ToList();
        var platforms = new Dictionary<Guid, PlatformTypeLookup>();
        var pendingIds = requestedIds;

        while (pendingIds.Count > 0)
        {
            var rows = await unitOfWork.Platform
                .FindByCondition(platform => pendingIds.Contains(platform.Id), trackChanges: false)
                .Select(platform => new PlatformTypeLookup
                {
                    Id = platform.Id,
                    ParentId = platform.PlatformParantId,
                    TypeName = platform.PlatformType == null ? null : platform.PlatformType.NameEn
                })
                .ToListAsync(cancellationToken);

            foreach (var row in rows)
                platforms[row.Id] = row;

            pendingIds = rows
                .Where(row => row.ParentId.HasValue && !platforms.ContainsKey(row.ParentId.Value))
                .Select(row => row.ParentId!.Value)
                .Distinct()
                .ToList();
        }

        var result = new Dictionary<Guid, string?>();
        foreach (var requestedId in requestedIds)
        {
            var visited = new HashSet<Guid>();
            var currentId = requestedId;
            string? typeName = null;

            while (visited.Add(currentId) && platforms.TryGetValue(currentId, out var platform))
            {
                if (!string.IsNullOrWhiteSpace(platform.TypeName))
                {
                    typeName = platform.TypeName;
                    break;
                }

                if (!platform.ParentId.HasValue)
                    break;

                currentId = platform.ParentId.Value;
            }

            result[requestedId] = typeName;
        }

        return result;
    }

    private static string? GetPlatformType(
        OrderItem? item,
        IReadOnlyDictionary<Guid, string?> platformTypeNames)
        => item is null
            ? null
            : platformTypeNames.GetValueOrDefault(item.Product.PlatformId);

    private sealed class PlatformTypeLookup
    {
        public Guid Id { get; init; }
        public Guid? ParentId { get; init; }
        public string? TypeName { get; init; }
    }

    /// Decrypts the provider's serial for display without ever persisting the plaintext.
    private string DecryptForDisplay(CardIssuance issuance)
    {
        if (issuance.Status != CardIssuanceStatus.Issued)
            return string.Empty;
        // Older purchases can predate encrypted storage entirely.
        if (string.IsNullOrWhiteSpace(issuance.EncryptedSerial))
            return issuance.SerialCode ?? string.Empty;

        try
        {
            if (issuance.EncryptedSerial.StartsWith(ProtectedSerialPrefix, StringComparison.Ordinal))
                return serialProtector.Unprotect(issuance.EncryptedSerial[ProtectedSerialPrefix.Length..]);

            return likeCardService.DecryptSerial(issuance.EncryptedSerial);
        }
        catch (Exception ex)
        {
            // Historical rows may contain the code in SerialCode from before encrypted storage
            // was introduced. Never write new values there, but keep those purchases readable.
            if (!string.IsNullOrWhiteSpace(issuance.SerialCode))
                return issuance.SerialCode;

            logger.LogError(ex, "Failed to decrypt serial for issuance {IssuanceId}", issuance.Id);
            return string.Empty;
        }
    }

    
    private static bool RequiresBeinActivation(OrderItem? item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.Product.PremiumPlanId))
            return false;

        var isBeinEligibleProduct =
            (item.Product.ProductType == ProductType.CardPremium && item.Product.IsSubscription) ||
            item.Product.ProductType == ProductType.DevicePremium;

        return isBeinEligibleProduct &&
               item.Order?.PaymentStatus == PaymentStatus.Paid &&
               item.Order.Status is not (OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Refunded) &&
               item.BeinConnectSubscription is { IsClaimed: false } &&
               string.IsNullOrWhiteSpace(item.BeinSubscriptionJson);
    }

    // Nojoom-device fulfillment never creates a CardIssuance row for these items (see
    // IsProviderCardItem), so they're invisible to every card-shaped response unless added back in
    // explicitly here.
    private static IEnumerable<OrderItem> DevicePremiumBeinItems(Order order)
        => order.OrderItems.Where(item =>
            item.Product.ProductType == ProductType.DevicePremium &&
            !string.IsNullOrWhiteSpace(item.Product.PremiumPlanId));

    private static IssuedCardDTO BuildDevicePremiumCardEntry(
        OrderItem item,
        IReadOnlyDictionary<Guid, string?> platformTypeNames)
        => new()
        {
            // There is no CardIssuance row to key off of - the BeIN placeholder's id is the closest
            // stable identifier once it exists, falling back to the order item id before that.
            CardId = item.BeinConnectSubscription?.Id ?? item.Id,
            OrderItemId = item.Id,
            ApiProductId = item.Product.ApiProductId,
            ProductName = item.Name,
            ProductType = GetPlatformType(item, platformTypeNames),
            SerialCode = string.Empty,
            Status = item.BeinConnectSubscription is not null ? CardIssuanceStatus.Issued : CardIssuanceStatus.Pending,
            RequiresBeinActivation = RequiresBeinActivation(item),
            BeinSubscription = ReadBeinSubscription(item)
        };

    private static IssuedCardSummaryDTO BuildDevicePremiumCardSummaryEntry(
        OrderItem item,
        IReadOnlyDictionary<Guid, string?> platformTypeNames)
        => new()
        {
            CardId = item.BeinConnectSubscription?.Id ?? item.Id,
            OrderItemId = item.Id,
            ApiProductId = item.Product.ApiProductId,
            ProductName = item.Name,
            ProductType = GetPlatformType(item, platformTypeNames),
            Status = item.BeinConnectSubscription is not null ? CardIssuanceStatus.Issued : CardIssuanceStatus.Pending,
            RequiresBeinActivation = RequiresBeinActivation(item),
            BeinSubscription = ReadBeinSubscription(item)
        };

    private static System.Text.Json.JsonElement? ReadBeinSubscription(OrderItem? item)
    {
        var subscriptionJson = item?.BeinSubscriptionJson;
        if (string.IsNullOrWhiteSpace(subscriptionJson))
            return null;

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(subscriptionJson);
            return BeinSubscriptionPayload.ForClient(document.RootElement);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private async Task<(List<CardIssuance> Rows, string? Error, string? ErrorCode)> IssueAllCardsAsync(
        Order order,
        CancellationToken cancellationToken)
    {
        var (nojoomRows, nojoomError) = await IssueNojoomCardsAsync(order, cancellationToken);
        var (likeCardRows, likeCardError, likeCardErrorCode) = await IssueLikeCardCardsAsync(order, cancellationToken);

        var errors = new[] { nojoomError, likeCardError }
            .Where(error => !string.IsNullOrWhiteSpace(error))
            .ToList();

        return (
            nojoomRows.Concat(likeCardRows).ToList(),
            errors.Count == 0 ? null : string.Join("; ", errors),
            likeCardErrorCode);
    }

    private async Task<(List<CardIssuance> Rows, string? Error)> IssueNojoomCardsAsync(
        Order order,
        CancellationToken cancellationToken)
    {
        var nojoomItems = order.OrderItems
            .Where(item => item.Product.Source == ProductSource.Nojoom
                           && item.Product.ProductType is ProductType.Card
                               or ProductType.CardPremium
                               or ProductType.Subscription)
            .ToList();

        if (nojoomItems.Count == 0)
            return ([], null);

        var itemIds = nojoomItems.Select(item => item.Id).ToList();
        var rows = await unitOfWork.CardIssuance
            .FindByCondition(
                issuance => issuance.OrderId == order.Id
                            && issuance.Source == ProductSource.Nojoom
                            && itemIds.Contains(issuance.OrderItemId),
                trackChanges: true)
            .ToListAsync(cancellationToken);

        var quantityByItemId = nojoomItems.ToDictionary(item => item.Id, item => item.Quantity);
        rows = rows
            .Where(row => quantityByItemId.TryGetValue(row.OrderItemId, out var quantity)
                          && row.UnitIndex < quantity)
            .ToList();

        var missingReservations = new List<string>();
        var newRows = new List<CardIssuance>();

        foreach (var item in nojoomItems)
        {
            var missingCount = Math.Max(0, item.Quantity - item.ProviderReservationIds.Count);
            if (missingCount > 0)
            {
                try
                {
                    var reservations = await reservationService.ReserveAsync(
                        item.Product,
                        missingCount,
                        cancellationToken);
                    item.AddProviderReservations(reservations);
                    unitOfWork.OrderItem.Update(item);
                }
                catch (Exception ex)
                {
                    missingReservations.Add(item.Name);
                    logger.LogError(ex,
                        "Could not backfill {MissingCount} Nojoom holds for order item {OrderItemId}",
                        missingCount,
                        item.Id);
                    continue;
                }
            }

            var holds = item.ProviderReservationIds.Take(item.Quantity).ToList();
            if (holds.Count < item.Quantity)
            {
                missingReservations.Add(item.Name);
                continue;
            }

            for (var unitIndex = 0; unitIndex < holds.Count; unitIndex++)
            {
                var holdId = holds[unitIndex];
                if (rows.Any(row => row.OrderItemId == item.Id && row.UnitIndex == unitIndex))
                    continue;

                var row = new CardIssuance
                {
                    Id = Guid.NewGuid(),
                    CreatedAt = DateTime.UtcNow,
                    OrderId = order.Id,
                    OrderItemId = item.Id,
                    ProductId = item.ProductId,
                    ApiProductId = item.Product.ApiProductId,
                    Source = ProductSource.Nojoom,
                    UnitIndex = unitIndex,
                    // For Nojoom this field stores the opaque hold id; for LikeCard it stores
                    // the provider bulk-order id. Neither value is exposed through app DTOs.
                    BulkOrderId = holdId,
                    ReferenceId = order.OrderNumber,
                    Status = CardIssuanceStatus.Pending
                };
                rows.Add(row);
                newRows.Add(row);
            }
        }

        if (newRows.Count > 0)
        {
            await unitOfWork.ExecuteInTransactionAsync(_ =>
            {
                foreach (var row in newRows)
                    unitOfWork.CardIssuance.Create(row);
                return Task.CompletedTask;
            }, cancellationToken);
        }

        // Existing rows were queried with tracking and new rows must remain Added until the
        // outer locked transaction saves. Calling Update here would turn unsaved rows into
        // Modified rows and make EF issue UPDATEs for records that do not exist yet.

        var errors = new List<string>();
        if (missingReservations.Count > 0)
            errors.Add($"Missing Nojoom reservations for: {string.Join(", ", missingReservations.Distinct())}.");

        var itemsById = nojoomItems.ToDictionary(item => item.Id);

        foreach (var row in rows.Where(row => row.Status != CardIssuanceStatus.Issued))
        {
            try
            {
                var result = await cardsService.PurchaseCardAsync(row.BulkOrderId, cancellationToken);
                var item = itemsById[row.OrderItemId];
                var isSubscription = item.Product.ProductType == ProductType.Subscription;
                var purchaseSucceeded = isSubscription
                    ? result.IsProviderConfirmed
                    : result.IsSuccess && !string.IsNullOrWhiteSpace(result.CardCode);

                if (!purchaseSucceeded)
                {
                    row.Status = CardIssuanceStatus.Failed;
                    row.UpdatedAt = DateTime.UtcNow;
                    errors.Add(isSubscription
                        ? $"Nojoom did not confirm subscription {row.Id}."
                        : $"Nojoom did not issue card {row.Id}.");
                    continue;
                }

                row.EncryptedSerial = string.IsNullOrWhiteSpace(result.CardCode)
                    ? string.Empty
                    : ProtectedSerialPrefix + serialProtector.Protect(result.CardCode);
                row.SerialCode = string.Empty;
                if (result.CardId.HasValue)
                    row.ReferenceId = result.CardId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                row.Status = CardIssuanceStatus.Issued;
                row.UpdatedAt = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                row.Status = CardIssuanceStatus.Failed;
                row.UpdatedAt = DateTime.UtcNow;
                errors.Add($"Nojoom issuance failed for card {row.Id}.");
                logger.LogError(ex, "Nojoom purchase failed for issuance {IssuanceId}", row.Id);
            }
        }

        return (rows, errors.Count == 0 ? null : string.Join("; ", errors));
    }

    private async Task<(List<CardIssuance> Rows, string? Error, string? ErrorCode)> IssueLikeCardCardsAsync(
        Order order,
        CancellationToken cancellationToken)
    {
        var likeCardItems = order.OrderItems
            .Where(i => i.Product.Source == ProductSource.LikeCard
                        && i.Product.ProductType is not ProductType.Device and not ProductType.DevicePremium)
            .ToList();

        if (likeCardItems.Count == 0)
            return ([], null, null);

        var itemIds = likeCardItems.Select(item => item.Id).ToList();
        var existing = await unitOfWork.CardIssuance
            .FindByCondition(
                c => c.OrderId == order.Id
                     && c.Source == ProductSource.LikeCard
                     && itemIds.Contains(c.OrderItemId),
                trackChanges: true)
            .ToListAsync(cancellationToken);

        var quantityByItemId = likeCardItems.ToDictionary(item => item.Id, item => item.Quantity);
        existing = existing
            .Where(row => quantityByItemId.TryGetValue(row.OrderItemId, out var quantity)
                          && row.UnitIndex < quantity)
            .ToList();

        string bulkOrderId;

        if (existing.Count == 0)
        {
            var requests = likeCardItems.Select(i =>
                new LikeCardOrderItemRequest(i.Product.ApiProductId, i.Quantity, i.Id.ToString()));

            LikeCardBulkOrderResult bulk;
            try
            {
                bulk = await likeCardService.CreateBulkOrderAsync(order.OrderNumber, requests, cancellationToken);
            }
            catch (LikeCardApiException ex) when (IsInsufficientLikeCardBalance(ex.Message))
            {
                logger.LogWarning(
                    "LikeCard wallet balance is insufficient for order {OrderNumber}.",
                    order.OrderNumber);
                return (
                    [],
                    "The LikeCard wallet balance is insufficient. Top up the provider wallet, then confirm this checkout again.",
                    FulfillmentResponse.LikeCardInsufficientBalanceErrorCode);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "LikeCard bulk order failed for order {OrderNumber}", order.OrderNumber);
                return ([], $"LikeCard issuance failed: {ex.Message}", null);
            }

            if (!bulk.IsSuccess || string.IsNullOrWhiteSpace(bulk.BulkOrderId))
            {
                logger.LogError("LikeCard bulk order returned no id for order {OrderNumber}", order.OrderNumber);
                return ([], "LikeCard did not accept the order (no bulk order id returned).", null);
            }

            bulkOrderId = bulk.BulkOrderId;

            foreach (var item in likeCardItems)
                for (var unitIndex = 0; unitIndex < item.Quantity; unitIndex++)
                    existing.Add(new CardIssuance
                    {
                        Id = Guid.NewGuid(),
                        CreatedAt = DateTime.UtcNow,
                        OrderId = order.Id,
                        OrderItemId = item.Id,
                        ProductId = item.ProductId,
                        ApiProductId = item.Product.ApiProductId,
                        Source = ProductSource.LikeCard,
                        UnitIndex = unitIndex,
                        BulkOrderId = bulkOrderId,
                        ReferenceId = order.OrderNumber,
                        Status = CardIssuanceStatus.Pending
                    });

            await unitOfWork.ExecuteInTransactionAsync(_ =>
            {
                foreach (var row in existing)
                    unitOfWork.CardIssuance.Create(row);
                return Task.CompletedTask;
            }, cancellationToken);
        }
        else
        {
            bulkOrderId = existing[0].BulkOrderId;
        }

        if (existing.All(c => c.Status == CardIssuanceStatus.Issued))
            return (existing, null, null);

        var fillError = await FillSerialsAsync(existing, bulkOrderId, cancellationToken);
        return (existing, fillError, null);
    }

    private static bool IsInsufficientLikeCardBalance(string message)
        => message.Contains("not enough pocket money", StringComparison.OrdinalIgnoreCase)
           || message.Contains("insufficient balance", StringComparison.OrdinalIgnoreCase)
           || message.Contains("insufficient pocket money", StringComparison.OrdinalIgnoreCase);

    private async Task<string?> FillSerialsAsync(List<CardIssuance> rows, string bulkOrderId, CancellationToken cancellationToken)
    {
        LikeCardBulkOrderDetailsResult? details = null;
        string? lastError = null;

        for (var attempt = 0; attempt < MaxSerialPolls; attempt++)
        {
            try
            {
                details = await likeCardService.GetBulkOrderAsync(bulkOrderId, cancellationToken);
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                logger.LogWarning(ex, "LikeCard get_bulk_order failed for {BulkOrderId} (attempt {Attempt})", bulkOrderId, attempt + 1);
            }

            if (details is not null && details.IsSuccess && details.Orders.Any(o => o.Serials.Count > 0))
                break;

            if (attempt < MaxSerialPolls - 1)
                await Task.Delay(PollDelay, cancellationToken);
        }

        if (details is null || !details.IsSuccess)
            return lastError is null
                ? "Cards were ordered but serials are not ready yet."
                : $"Could not retrieve issued cards: {lastError}";

        foreach (var detail in details.Orders)
        {
            var productRows = rows
                .Where(r => r.ApiProductId == detail.ProductId)
                .ToList();
            var claimedRows = new HashSet<Guid>();

            foreach (var serial in detail.Serials)
            {
                // On a retry, bind the provider serial back to the row where it was first stored.
                // This both recovers Failed rows and prevents an already-issued serial from being
                // assigned to a different row when only part of a bulk order needs another pass.
                var row = productRows.FirstOrDefault(r =>
                    string.Equals(r.EncryptedSerial, serial.SerialCode, StringComparison.Ordinal));

                if (row?.Status == CardIssuanceStatus.Issued)
                    continue;

                row ??= productRows.FirstOrDefault(r =>
                    !claimedRows.Contains(r.Id)
                    && r.Status is CardIssuanceStatus.Pending or CardIssuanceStatus.Failed
                    && string.IsNullOrWhiteSpace(r.EncryptedSerial));
                row ??= productRows.FirstOrDefault(r =>
                    !claimedRows.Contains(r.Id)
                    && r.Status is CardIssuanceStatus.Pending or CardIssuanceStatus.Failed);

                if (row is null)
                    continue;

                claimedRows.Add(row.Id);
                row.EncryptedSerial = serial.SerialCode;
                row.ValidTo = serial.ValidTo;
                try
                {
                    // Decrypted here only to confirm the serial is actually redeemable before
                    // marking it Issued - the plaintext itself is never persisted (see
                    // DecryptForDisplay, which re-derives it on demand from EncryptedSerial).
                    likeCardService.DecryptSerial(serial.SerialCode);
                    row.Status = CardIssuanceStatus.Issued;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to decrypt LikeCard serial for issuance {IssuanceId}", row.Id);
                    row.Status = CardIssuanceStatus.Failed;
                }
                row.UpdatedAt = DateTime.UtcNow;
            }
        }

        // All rows are tracked (either queried with tracking or registered through Create), so
        // their changed serial/status values will be detected by the outer transaction's save.

        if (rows.Any(r => r.Status == CardIssuanceStatus.Failed))
            return "Some issued cards could not be decrypted. Verify the LikeCard encryption settings and try again.";

        return rows.Any(r => r.Status == CardIssuanceStatus.Pending)
            ? "Some cards are still being issued. Try confirming again shortly."
            : null;
    }

    private static bool IsProviderCardItem(OrderItem item)
        => item.Product.Source switch
        {
            ProductSource.Nojoom => item.Product.ProductType is ProductType.Card
                or ProductType.CardPremium
                or ProductType.Subscription,
            ProductSource.LikeCard => item.Product.ProductType is not ProductType.Device and not ProductType.DevicePremium,
            _ => false
        };
}
