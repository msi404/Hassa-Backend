using FluentValidation;
using Hassa_Backend.Extensions;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Services.Interfaces;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class ClientAddressService(
    IUnitOfWork unitOfWork,
    IValidator<ClientAddressCreateDTO> createValidator,
    IValidator<ClientAddressUpdateDTO> updateValidator)
    : ServiceBase<ClientAddress, ClientAddressDTO, ClientAddressCreateDTO, ClientAddressUpdateDTO, ClientAddressFilterDTO>(
        unitOfWork, createValidator, updateValidator), IClientAddressService
{
    public async Task<IReadOnlyList<ClientAddressDTO>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => await Repository
            .FindByCondition(address => address.UserId == userId, trackChanges: false)
            .OrderByMostRecentlyChanged()
            .ProjectToType<ClientAddressDTO>()
            .ToListAsync(cancellationToken);

    protected override IQueryable<ClientAddress> ApplyFilter(IQueryable<ClientAddress> query, ClientAddressFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (filter.UserID.HasValue)
            query = query.Where(x => x.UserId == filter.UserID.Value);
        if (!string.IsNullOrWhiteSpace(filter.SeconderyPhone))
            query = query.Where(x => x.SeconderyPhone.Contains(filter.SeconderyPhone));
        if (!string.IsNullOrWhiteSpace(filter.AdressText))
            query = query.Where(x => x.AdressText.Contains(filter.AdressText));
        if (!string.IsNullOrWhiteSpace(filter.AddressPoint))
            query = query.Where(x => x.AddressPoint.Contains(filter.AddressPoint));
        if (filter.RegionId.HasValue)
            query = query.Where(x => x.RegionId == filter.RegionId.Value);

        return query;
    }
}
