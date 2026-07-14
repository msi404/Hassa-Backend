using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IPlatformService
    : IServiceBase<PlatformDTO, PlatformCreateDTO, PlatformUpdateDTO, PlatformFilterDTO>
{
}
