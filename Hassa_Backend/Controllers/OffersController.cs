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
public sealed class OffersController(IOfferService offers) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [SwaggerGroup("app", "dashboard")]
    public async Task<IActionResult> GetAll([FromQuery] OfferFilterDTO filter)
    {
        var result = await offers.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    [SwaggerGroup("app", "dashboard")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var dto = await offers.GetById(id);
        var response = dto is null
            ? BaseResponse<OfferResponse>.Fail("Offer not found.", StatusCodes.Status404NotFound)
            : BaseResponse<OfferResponse>.Success(dto);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    [SwaggerGroup("dashboard")]
    public async Task<IActionResult> Create([FromBody] CreateOfferRequest request)
    {
        var created = await offers.Create(request);
        var response = BaseResponse<OfferResponse>.Success(created, "Offer created successfully.", StatusCodes.Status201Created);
        return StatusCode(response.StateCode, response);
    }

    [HttpPut("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    [SwaggerGroup("dashboard")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOfferRequest request)
    {
        var updated = await offers.Update(id, request);
        var response = updated is null
            ? BaseResponse<OfferResponse>.Fail("Offer not found.", StatusCodes.Status404NotFound)
            : BaseResponse<OfferResponse>.Success(updated, "Offer updated successfully.");
        return StatusCode(response.StateCode, response);
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    [SwaggerGroup("dashboard")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await offers.Delete(id);
        var response = deleted
            ? BaseResponse<bool>.Success(true, "Offer deleted successfully.")
            : BaseResponse<bool>.Fail("Offer not found.", StatusCodes.Status404NotFound);
        return StatusCode(response.StateCode, response);
    }
}
