using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IPlatformTypeService
    : IServiceBase<PlatformTypeDTO, PlatformTypeCreateDTO, PlatformTypeUpdateDTO, PlatformTypeFilterDTO>
{
}
