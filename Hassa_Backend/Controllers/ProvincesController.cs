using Hassa_Backend.ActionFilter;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
public sealed class ProvincesController(IProvinceService service)
    : CrudControllerBase<ProvinceDTO, ProvinceCreateDTO, ProvinceUpdateDTO, ProvinceFilterDTO>(service);
