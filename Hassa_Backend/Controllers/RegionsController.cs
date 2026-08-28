using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
[SwaggerWriteGroup("dashboard")]
public sealed class RegionsController(IServiceManger services)
    : PublicReadCrudControllerBase<RegionDTO, RegionCreateDTO, RegionUpdateDTO, RegionFilterDTO>(services.RegionService);
