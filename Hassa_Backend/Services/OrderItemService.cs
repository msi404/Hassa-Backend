using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class OrderItemService(
    IRepositoryManger repository,
    IValidator<OrderItemCreateDTO> createValidator,
    IValidator<OrderItemUpdateDTO> updateValidator)
    : ServiceBase<OrderItem, OrderItemDTO, OrderItemCreateDTO, OrderItemUpdateDTO, OrderItemFilterDTO>(
        repository, repository.OrderItem, createValidator, updateValidator), IOrderItemService
{
    protected override IQueryable<OrderItem> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(i => i.Pricing);

    protected override IQueryable<OrderItem> ApplyFilter(IQueryable<OrderItem> query, OrderItemFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (filter.Quantity.HasValue)
            query = query.Where(x => x.Quantity == filter.Quantity.Value);
        if (filter.Status.HasValue)
            query = query.Where(x => x.Status == filter.Status.Value);
        if (filter.PricingId.HasValue)
            query = query.Where(x => x.PricingId == filter.PricingId.Value);

        return query;
    }
}
