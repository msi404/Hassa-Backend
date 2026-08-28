using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public abstract class CrudControllerBase<TDto, TCreateDto, TUpdateDto, TFilterDto>(
    IServiceBase<TDto, TCreateDto, TUpdateDto, TFilterDto> service) : ControllerBase
{
    protected readonly IServiceBase<TDto, TCreateDto, TUpdateDto, TFilterDto> Service = service;

    [HttpGet]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public virtual async Task<IActionResult> GetAll([FromQuery] TFilterDto filter)
    {
        var result = await Service.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public virtual async Task<IActionResult> GetById(Guid id)
    {
        var dto = await Service.GetById(id);
        var response = dto is null
            ? BaseResponse<TDto>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<TDto>.Success(dto);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> Create([FromBody] TCreateDto dto)
    {
        var created = await Service.Create(dto);
        var response = BaseResponse<TDto>.Success(created, "Created successfully.", StatusCodes.Status201Created);
        return StatusCode(response.StateCode, response);
    }

    [HttpPut("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> Update(Guid id, [FromBody] TUpdateDto dto)
    {
        var updated = await Service.Update(id, dto);
        var response = updated is null
            ? BaseResponse<TDto>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<TDto>.Success(updated, "Updated successfully.");
        return StatusCode(response.StateCode, response);
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await Service.Delete(id);
        var response = deleted
            ? BaseResponse<bool>.Success(true, "Deleted successfully.")
            : BaseResponse<bool>.Fail("Resource not found.", StatusCodes.Status404NotFound);
        return StatusCode(response.StateCode, response);
    }
}
