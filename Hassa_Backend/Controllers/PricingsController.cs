using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("dashboard")]
public sealed class PricingsController(IServiceManger services)
    : CrudControllerBase<PricingDTO, PricingCreateDTO, PricingUpdateDTO, PricingFilterDTO>(services.PricingService);
