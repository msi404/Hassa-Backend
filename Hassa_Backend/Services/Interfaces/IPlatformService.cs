using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IPlatformService : IServiceBase<PlatformDTO, PlatformCreateDTO, PlatformUpdateDTO, PlatformFilterDTO>
{
    Task<BaseResponse<PagedList<PlatformDTO>>> GetParantPlatform(PlatformFilterDTO filter);
    Task<BaseResponse<PagedList<PlatformDTO>>> GetLeafPlatform(PlatformFilterDTO filter);
    


}
