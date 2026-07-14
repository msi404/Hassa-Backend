using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Services.Interfaces;

public interface IProvinceService
    : IServiceBase<ProvinceDTO, ProvinceCreateDTO, ProvinceUpdateDTO, ProvinceFilterDTO>
{
}
