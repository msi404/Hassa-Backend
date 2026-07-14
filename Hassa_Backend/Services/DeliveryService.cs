using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class DeliveryService(
    IRepositoryManger repository,
    IValidator<DeliveryCreateDTO> createValidator,
    IValidator<DeliveryUpdateDTO> updateValidator)
    : ServiceBase<Delivery, DeliveryDTO, DeliveryCreateDTO, DeliveryUpdateDTO, DeliveryFilterDTO>(
        repository, repository.Delivery, createValidator, updateValidator), IDeliveryService
{
    protected override IQueryable<Delivery> ApplyFilter(IQueryable<Delivery> query, DeliveryFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.HoldId))
            query = query.Where(x => x.HoldId.Contains(filter.HoldId));
        if (!string.IsNullOrWhiteSpace(filter.DeliveryError))
            query = query.Where(x => x.DeliveryError.Contains(filter.DeliveryError));

        return query;
    }
}
