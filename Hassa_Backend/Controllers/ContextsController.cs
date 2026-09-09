using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class ContextsController(IPromotionService promotionService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] PromotionContextFilterDTO filter,
        CancellationToken cancellationToken)
    {
        var result = await promotionService.GetContextsAsync(filter, cancellationToken);
        var response = BaseResponse<PagedList<PromotionContextDTO>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await promotionService.GetContextByIdAsync(id, cancellationToken);
        var response = result is null
            ? BaseResponse<PromotionContextDTO>.Fail("Context not found.", StatusCodes.Status404NotFound)
            : BaseResponse<PromotionContextDTO>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("by-promotion/{promotionId:guid}")]
    public async Task<IActionResult> GetByPromotion(Guid promotionId, CancellationToken cancellationToken)
    {
        var result = await promotionService.GetContextByPromotionIdAsync(promotionId, cancellationToken);
        var response = result is null
            ? BaseResponse<PromotionContextDTO>.Fail("Context not found.", StatusCodes.Status404NotFound)
            : BaseResponse<PromotionContextDTO>.Success(result);
        return StatusCode(response.StateCode, response);
    }
}
