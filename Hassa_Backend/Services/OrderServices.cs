using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Interfaces;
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
        var entity = await Repository
            .FindByCondition(e => e.Id == id, trackChanges: true)
            .Include(e => e.OrderItems)
                .ThenInclude(item => item.Product)
            .FirstOrDefaultAsync();
        if (entity is null) return default;

        dto.Adapt(entity);
        entity.Id = id;
        entity.UpdatedAt = DateTime.UtcNow;

        var shouldDispatch = entity.Status == OrderStatus.Confirmed &&
                             entity.PaymentStatus == PaymentStatus.Paid &&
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
