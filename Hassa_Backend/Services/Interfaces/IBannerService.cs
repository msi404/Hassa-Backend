using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IBannerService : IServiceBase<BannerDTO, BannerCreateDTO, BannerUpdateDTO, BannerFilterDTO>
{
}
