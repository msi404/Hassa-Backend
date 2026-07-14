using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Services.Interfaces;

public interface IRegionService
    : IServiceBase<RegionDTO, RegionCreateDTO, RegionUpdateDTO, RegionFilterDTO>
{
}
