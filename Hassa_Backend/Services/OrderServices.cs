using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class OrderService(
    IUnitOfWork unitOfWork,
    IValidator<OrderCreateDTO> createValidator,
    IValidator<OrderUpdateDTO> updateValidator)
    : ServiceBase<Order, OrderDTO, OrderCreateDTO, OrderUpdateDTO, OrderFilterDTO>(
        unitOfWork, createValidator, updateValidator), IOrderService
{
    protected override IQueryable<Order> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(o => o.OrderItems);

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
}
