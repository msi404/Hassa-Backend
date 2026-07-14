using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IPricingService
    : IServiceBase<PricingDTO, PricingCreateDTO, PricingUpdateDTO, PricingFilterDTO>
{
}
