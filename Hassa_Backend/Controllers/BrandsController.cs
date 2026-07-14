using Hassa_Backend.ActionFilter;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
public sealed class BrandsController(IBrandService service)
    : CrudControllerBase<BrandDTO, BrandCreateDTO, BrandUpdateDTO, BrandFilterDTO>(service);
