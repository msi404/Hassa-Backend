using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IPromotionService
    : IServiceBase<PromotionDTO, PromotionCreateDTO, PromotionUpdateDTO, PromotionFilterDTO>
{
}
