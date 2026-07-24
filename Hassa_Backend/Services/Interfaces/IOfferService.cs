using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IOfferService
{
    Task<PagedList<object>> GetAll(OfferFilterDTO filter);
    Task<OfferResponse?> GetById(Guid id);
    Task<OfferResponse> Create(CreateOfferRequest request);
    Task<OfferResponse?> Update(Guid id, UpdateOfferRequest request);
    Task<bool> Delete(Guid id);
}
