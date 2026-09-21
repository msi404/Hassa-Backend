using FluentValidation;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Services.Payments;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class OrderService(
    IUnitOfWork unitOfWork,
    IValidator<OrderCreateDTO> createValidator,
    IValidator<OrderUpdateDTO> updateValidator,
    IDeliveryDispatchService deliveryDispatchService)
    : ServiceBase<Order, OrderDTO, OrderCreateDTO, OrderUpdateDTO, OrderFilterDTO>(
        unitOfWork, createValidator, updateValidator), IOrderService
{
    public async Task<OrderDTO?> GetForUserAsync(Guid userId, Guid orderId, CancellationToken cancellationToken = default)
        => await Query(trackChanges: false)
            .Where(o => o.Id == orderId && o.UserId == userId)
            .ProjectToType<OrderDTO>()
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PagedList<OrderDTO>> GetAllForUserAsync(
        Guid userId,
        OrderFilterDTO filter,
        CancellationToken cancellationToken = default)
    {
        // Never trust the incoming filter for ownership; the route is specifically current-user
        // order history and must remain scoped even if a different UserId was supplied.
        filter.UserId = userId;

        // "My orders" is order history, not cart/checkout state - unpaid orders (draft, pending
        // payment, failed, cancelled) aren't purchases and must never show up here regardless of
        // what PaymentStatus the caller asked to filter by.
        filter.PaymentStatus = PaymentStatus.Paid;

        var query = ApplyFilter(Query(trackChanges: false), filter);
        query = ApplySearch(query, filter.Search);
        query = ApplySort(query, filter);

        var projected = query.ProjectToType<OrderDTO>();
        return await PagedList<OrderDTO>.Create(projected, filter.PageNumber, filter.PageSize);
    }

    // Honours the explicit SortByDate option; otherwise falls back to the generic SortBy/SortDir.
    protected override IQueryable<Order> ApplySort(IQueryable<Order> query, OrderFilterDTO filter)
        => filter.SortByDate switch
        {
            OrderDateSort.Newest => query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id),
            OrderDateSort.Oldest => query.OrderBy(o => o.CreatedAt).ThenBy(o => o.Id),
            _ => base.ApplySort(query, filter)
        };

    protected override IQueryable<Order> ApplyFilter(IQueryable<Order> query, OrderFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);
        if (filter.Status.HasValue && filter.OrderStatus.HasValue && filter.Status != filter.OrderStatus)
            throw new ArgumentException("Status and OrderStatus must agree when both are supplied.");
        query = OrderSelection.Apply(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.OrderNumber))
            query = query.Where(x => x.OrderNumber.Contains(filter.OrderNumber));
        if (filter.UserId.HasValue)
            query = query.Where(x => x.UserId == filter.UserId.Value);
        if (!string.IsNullOrWhiteSpace(filter.Currency))
            query = query.Where(x => x.Currency == filter.Currency);

        return query;
    }

    // Order approval (transition into OrderStatus.Confirmed) is currently driven through this
    // generic update endpoint rather than a dedicated "approve" action; once approved, the order
    // is handed to delivery dispatch exactly once.
    public override async Task<OrderDTO?> Update(Guid id, OrderUpdateDTO dto)
    {
        var lockKey = await Repository.FindByCondition(order => order.Id == id, false)
            .Select(order => order.PaymentId ?? order.Id).FirstOrDefaultAsync();

        // The field update commits as its own transaction before dispatch is even attempted, and
        // dispatch (a real, non-reversible courier call) commits as a second, separate one. That
        // way a failure saving the dispatch result can never roll back the fact that the order
        // was approved, and - just as important - a later, unrelated save error can never roll
        // back a courier dispatch that already happened for real, which would otherwise get
        // silently repeated the next time this endpoint is retried.
        var updated = await UnitOfWork.ExecuteWithTransactionLockAsync(lockKey,
            _ => ApplyFieldUpdateAsync(id, dto));
        if (updated is null)
            return null;

        var (entity, shouldDispatch) = updated.Value;
        if (shouldDispatch)
            entity = await UnitOfWork.ExecuteWithTransactionLockAsync(lockKey,
                ct => DispatchOrderAsync(id, ct));

        return entity.Adapt<OrderDTO>();
    }

    private async Task<(Order Entity, bool ShouldDispatch)?> ApplyFieldUpdateAsync(Guid id, OrderUpdateDTO dto)
    {
        var entity = await Repository
            .FindByCondition(e => e.Id == id, trackChanges: true)
            .Include(e => e.Payment)
            .Include(e => e.OrderItems)
                .ThenInclude(item => item.Product)
            .Include(e => e.OrderItems)
                .ThenInclude(item => item.BeinConnectSubscription)
            .FirstOrDefaultAsync();
        if (entity is null) return null;

        var cashPending = entity.Payment is { Provider: PaymentProvider.CashOnDelivery, PaymentStatus: PaymentStatus.Pending };
        if (cashPending && dto.Status == OrderStatus.Confirmed)
        {
            if (entity.Status is OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Refunded or OrderStatus.Delivered)
                throw new InvalidOperationException("This cash order can no longer be dispatched.");
            CashOnDeliveryPolicy.Validate(entity);
            if (entity.Payment!.Amount != entity.TotalAmount)
                throw new InvalidOperationException("Cash payment amount does not match the order total.");
        }
        if (dto.Status == OrderStatus.Confirmed && entity.PaymentStatus != PaymentStatus.Paid && !cashPending)
            throw new InvalidOperationException("An order cannot be confirmed until its linked payment is verified as paid.");

        dto.Adapt(entity);
        entity.Id = id;
        entity.UpdatedAt = DateTime.UtcNow;

        var shouldDispatch = entity.Status == OrderStatus.Confirmed &&
                             (entity.PaymentStatus == PaymentStatus.Paid || cashPending) &&
                             entity.DeliveryId is null &&
                             deliveryDispatchService.RequiresDispatch(entity);

        Repository.Update(entity);

        return (entity, shouldDispatch);
    }

    private async Task<Order> DispatchOrderAsync(Guid id, CancellationToken cancellationToken)
    {
        var entity = await Repository
            .FindByCondition(e => e.Id == id, trackChanges: true)
            .Include(e => e.OrderItems)
                .ThenInclude(item => item.Product)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Order '{id}' was not found for dispatch.");

        if (entity.DeliveryId is not null)
            return entity;

        var delivery = await deliveryDispatchService.DispatchAsync(entity, cancellationToken);
        entity.DeliveryId = delivery.Id;
        entity.Delivery = delivery;
        entity.Status = delivery.Status == DeliveryStatus.Pending
            ? OrderStatus.Processing
            : OrderStatus.Sent;
        entity.UpdatedAt = DateTime.UtcNow;
        Repository.Update(entity);

        return entity;
    }
}
