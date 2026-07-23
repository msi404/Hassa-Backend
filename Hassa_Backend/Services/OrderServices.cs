using FluentValidation;
using Hassa_Backend.Helpers;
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
    protected override IQueryable<Order> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(o => o.OrderItems);

    public override async Task<OrderDTO> Create(OrderCreateDTO dto)
    {
        await createValidator.ValidateAndThrowAsync(dto);

        var userId = dto.UserId != Guid.Empty
            ? dto.UserId
            : CurrentUser.GetUserId() ?? throw new InvalidOperationException("Unable to resolve the order owner.");

        var order = new Order
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            UserId = userId,
            Currency = dto.Currency,
            OrderNumber = string.IsNullOrWhiteSpace(dto.OrderNumber) ? GenerateOrderNumber() : dto.OrderNumber,
            Comments = dto.Comments ?? string.Empty,
            PromotionId = dto.PromotionId,
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending
        };

        foreach (var item in dto.Items)
        {
            order.OrderItems.Add(new OrderItem(
                item.ServiceCode,
                item.ItemType,
                item.ExternalItemId,
                item.Name,
                item.Quantity,
                item.UnitPrice,
                item.DiscountAmount,
                item.TaxAmount,
                dto.Currency,
                item.HoldId));
        }

        order.RecalculateTotals();

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Create(order);
            return Task.CompletedTask;
        });

        return order.Adapt<OrderDTO>();
    }

    private static string GenerateOrderNumber()
        => $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..24];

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
            .FirstOrDefaultAsync();
        if (entity is null) return default;

        var wasApproved = entity.Status == OrderStatus.Confirmed;

        dto.Adapt(entity);
        entity.Id = id;
        entity.UpdatedAt = DateTime.UtcNow;

        var justApproved = !wasApproved && entity.Status == OrderStatus.Confirmed && entity.DeliveryId is null;

        await UnitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            if (justApproved)
            {
                var delivery = await deliveryDispatchService.DispatchAsync(entity, ct);
                entity.DeliveryId = delivery.Id;
            }

            Repository.Update(entity);
        });

        return entity.Adapt<OrderDTO>();
    }
}
