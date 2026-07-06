using Hassa_Backend.Data;
using Hassa_Backend.Entities.Models;
using Hassa_Backend.Interfaces;
using Hassa_Backend.RequestFeatures;

namespace Hassa_Backend.Repositories;

public class PricingRepository(RepositoryContext repositoryContext) : RepositoryBase<Pricing>(repositoryContext), IPricingRepository
{
    public async Task<PagedList<Pricing>> GetAllPrices(
        PricingParameters pricingParameters,
        bool trackChanges)
    {
        var query = FindAll(trackChanges)
            .OrderBy(p => p.TotalPrice);

        return await PagedList<Pricing>.ToPagedListAsync(
            query,
            pricingParameters.PageNumber,
            pricingParameters.PageSize);
    }
}