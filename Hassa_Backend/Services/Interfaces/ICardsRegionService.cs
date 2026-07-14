using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface ICardsRegionService
    : IServiceBase<CardsRegionDTO, CardRegionCreateDTO, CardRegionUpdateDTO, CardRegionFilterDTO>
{
}
