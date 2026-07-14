using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
public sealed class PromotionsController(IPromotionService service)
    : CrudControllerBase<PromotionDTO, PromotionCreateDTO, PromotionUpdateDTO, PromotionFilterDTO>(service);
