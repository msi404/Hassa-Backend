using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IBrandService
    : IServiceBase<BrandDTO, BrandCreateDTO, BrandUpdateDTO, BrandFilterDTO>
{
}
