using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class CardsRegionService(
    IRepositoryManger repository,
    IValidator<CardRegionCreateDTO> createValidator,
    IValidator<CardRegionUpdateDTO> updateValidator)
    : ServiceBase<CardsRegion, CardsRegionDTO, CardRegionCreateDTO, CardRegionUpdateDTO, CardRegionFilterDTO>(
        repository, repository.CardsRegion, createValidator, updateValidator), ICardsRegionService
{
    protected override IQueryable<CardsRegion> ApplyFilter(IQueryable<CardsRegion> query, CardRegionFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(x => x.Name.Contains(filter.Name));
        if (!string.IsNullOrWhiteSpace(filter.NameEn))
            query = query.Where(x => x.NameEn.Contains(filter.NameEn));
        if (!string.IsNullOrWhiteSpace(filter.ImagePath))
            query = query.Where(x => x.ImagePath.Contains(filter.ImagePath));

        return query;
    }
}
