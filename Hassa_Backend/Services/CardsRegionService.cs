using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class CardsRegionService(
    IUnitOfWork unitOfWork,
    IValidator<CardRegionCreateDTO> createValidator,
    IValidator<CardRegionUpdateDTO> updateValidator)
    : ServiceBase<CardsRegion, CardsRegionDTO, CardRegionCreateDTO, CardRegionUpdateDTO, CardRegionFilterDTO>(
        unitOfWork, createValidator, updateValidator), ICardsRegionService
{
    protected override IQueryable<CardsRegion> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(c => c.Products);

    protected override IQueryable<CardsRegion> ApplyFilter(IQueryable<CardsRegion> query, CardRegionFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(x => x.Name.Contains(filter.Name));
        if (!string.IsNullOrWhiteSpace(filter.NameEn))
            query = query.Where(x => x.NameEn.Contains(filter.NameEn));

        return query;
    }
}
