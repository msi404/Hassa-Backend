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

        if (!string.IsNullOrWhiteSpace(filter.OrderNumber))
            query = query.Where(x => x.OrderNumber.Contains(filter.OrderNumber));
        if (filter.UserId.HasValue)
            query = query.Where(x => x.UserId == filter.UserId.Value);
        if (filter.Status.HasValue)
            query = query.Where(x => x.Status == filter.Status.Value);
        if (filter.PaymentStatus.HasValue)
            query = query.Where(x => x.PaymentStatus == filter.PaymentStatus.Value);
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
        return await UnitOfWork.ExecuteWithTransactionLockAsync(lockKey,
            _ => UpdateCoreAsync(id, dto));
    }

    private async Task<OrderDTO?> UpdateCoreAsync(Guid id, OrderUpdateDTO dto)
    {
        var entity = await Repository
            .FindByCondition(e => e.Id == id, trackChanges: true)
            .Include(e => e.Payment)
            .Include(e => e.OrderItems)
                .ThenInclude(item => item.Product)
            .Include(e => e.OrderItems)
                .ThenInclude(item => item.BeinConnectSubscription)
            .FirstOrDefaultAsync();
        if (entity is null) return default;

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

        await UnitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (shouldDispatch)
            {
                var delivery = await deliveryDispatchService.DispatchAsync(entity, ct);
                entity.DeliveryId = delivery.Id;
                entity.Delivery = delivery;
                entity.Status = delivery.Status == DeliveryStatus.Pending
                    ? OrderStatus.Processing
                    : OrderStatus.Sent;
            }

            Repository.Update(entity);
        });

        return entity.Adapt<OrderDTO>();
    }
}
