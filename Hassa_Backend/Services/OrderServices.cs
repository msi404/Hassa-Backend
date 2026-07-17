using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class OrderService(
    IUnitOfWork unitOfWork,
    IValidator<OrderCreateDTO> createValidator,
    IValidator<OrderUpdateDTO> updateValidator,
    INojoomFulfillmentService nojoomFulfillmentService)
    : ServiceBase<Order, OrderDTO, OrderCreateDTO, OrderUpdateDTO, OrderFilterDTO>(
        unitOfWork, createValidator, updateValidator), IOrderService
{
    public override async Task<OrderDTO?> Update(Guid id, OrderUpdateDTO dto)
    {
        var previousStatus = await Repository
            .FindByCondition(o => o.Id == id, trackChanges: false)
            .Select(o => (OrderStatus?)o.Status)
            .FirstOrDefaultAsync();

        var result = await base.Update(id, dto);

        if (result is not null
            && dto.Status == OrderStatus.Confirmed
            && previousStatus != OrderStatus.Confirmed)
        {
            await nojoomFulfillmentService.FulfillOrderAsync(id);
        }

        return result;
    }

    protected override IQueryable<Order> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(o => o.Payment)
            .Include(o => o.Pricing)
            .Include(o => o.Promotion)
            .Include(o => o.Delivery)
            .Include(o => o.OrderItems);

    protected override IQueryable<Order> ApplyFilter(IQueryable<Order> query, OrderFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.OrderNumber))
            query = query.Where(x => x.OrderNumber.Contains(filter.OrderNumber));
        if (filter.Status.HasValue)
            query = query.Where(x => x.Status == filter.Status.Value);
        if (filter.Source.HasValue)
            query = query.Where(x => x.Source == filter.Source.Value);
        if (filter.PaymentId.HasValue)
            query = query.Where(x => x.PaymentId == filter.PaymentId.Value);
        if (filter.PricingId.HasValue)
            query = query.Where(x => x.PricingId == filter.PricingId.Value);
        if (filter.PromotionId.HasValue)
            query = query.Where(x => x.PromotionId == filter.PromotionId.Value);
        if (filter.DeliveryId.HasValue)
            query = query.Where(x => x.DeliveryId == filter.DeliveryId.Value);

        return query;
    }
}
