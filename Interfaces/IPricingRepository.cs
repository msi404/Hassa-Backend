using Hassa_Backend.Entities.Models;
using Hassa_Backend.RequestFeatures;

namespace Hassa_Backend.Interfaces;

public interface IPricingRepository : IRepositoryBase<Pricing>
{
    public Task<PagedList<Pricing>> GetAllPrices(PricingParameters pricingParameters ,bool trackChanges);
}