using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
public sealed class CardsRegionsController(ICardsRegionService service)
    : CrudControllerBase<CardsRegionDTO, CardRegionCreateDTO, CardRegionUpdateDTO, CardRegionFilterDTO>(service);
