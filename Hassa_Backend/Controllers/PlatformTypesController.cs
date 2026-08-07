using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
[SwaggerWriteGroup("dashboard")]
public sealed class PlatformTypesController(IServiceManger services)
    : CrudControllerBase<PlatformTypeDTO, PlatformTypeCreateDTO, PlatformTypeUpdateDTO, PlatformTypeFilterDTO>(
        services.PlatformTypeService);
