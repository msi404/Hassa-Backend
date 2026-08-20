using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class DeliveryService(
    IUnitOfWork unitOfWork,
    IValidator<DeliveryCreateDTO> createValidator,
    IValidator<DeliveryUpdateDTO> updateValidator)
    : ServiceBase<Delivery, DeliveryDTO, DeliveryCreateDTO, DeliveryUpdateDTO, DeliveryFilterDTO>(
        unitOfWork, createValidator, updateValidator), IDeliveryService
{
    protected override IQueryable<Delivery> ApplyFilter(IQueryable<Delivery> query, DeliveryFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (filter.Status.HasValue)
            query = query.Where(x => x.Status == filter.Status.Value);
        if (!string.IsNullOrWhiteSpace(filter.Provider))
            query = query.Where(x => x.Provider != null && x.Provider.Contains(filter.Provider));
        if (!string.IsNullOrWhiteSpace(filter.ExternalReference))
            query = query.Where(x => x.ExternalReference != null &&
                                     x.ExternalReference.Contains(filter.ExternalReference));

        return query;
    }
}
