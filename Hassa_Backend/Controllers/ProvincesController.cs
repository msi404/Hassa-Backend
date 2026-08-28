using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
[SwaggerWriteGroup("dashboard")]
public sealed class ProvincesController(IServiceManger services)
    : PublicReadCrudControllerBase<ProvinceDTO, ProvinceCreateDTO, ProvinceUpdateDTO, ProvinceFilterDTO>(services.ProvinceService);
