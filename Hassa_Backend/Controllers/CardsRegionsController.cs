using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

// Disabled for now (not deleted): CardsRegion is no longer part of the active product flow
// (Product.CardsRegionId is now optional). [NonController] pulls this out of routing/Swagger
// entirely - remove the attribute to bring it back.
[NonController]
[SwaggerGroup("app", "dashboard")]
public sealed class CardsRegionsController(IServiceManger services)
    : CrudControllerBase<CardsRegionDTO, CardRegionCreateDTO, CardRegionUpdateDTO, CardRegionFilterDTO>(services.CardsRegionService);
