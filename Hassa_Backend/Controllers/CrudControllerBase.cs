using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
public abstract class CrudControllerBase<TDto, TCreateDto, TUpdateDto, TFilterDto>(
    IServiceBase<TDto, TCreateDto, TUpdateDto, TFilterDto> service) : ControllerBase
{
    protected readonly IServiceBase<TDto, TCreateDto, TUpdateDto, TFilterDto> Service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] TFilterDto filter)
    {
        var result = await Service.GetAll(filter);
        return Ok(ApiResponse<PagedList<object>>.Success(result));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var dto = await Service.GetById(id);
        return dto is null
            ? NotFound(ApiResponse<TDto>.Fail("Resource not found.", StatusCodes.Status404NotFound))
            : Ok(ApiResponse<TDto>.Success(dto));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] TCreateDto dto)
    {
        var created = await Service.Create(dto);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<TDto>.Success(created, "Created successfully.", StatusCodes.Status201Created));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] TUpdateDto dto)
    {
        var updated = await Service.Update(id, dto);
        return updated is null
            ? NotFound(ApiResponse<TDto>.Fail("Resource not found.", StatusCodes.Status404NotFound))
            : Ok(ApiResponse<TDto>.Success(updated, "Updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await Service.Delete(id);
        return deleted
            ? Ok(ApiResponse<bool>.Success(true, "Deleted successfully."))
            : NotFound(ApiResponse<bool>.Fail("Resource not found.", StatusCodes.Status404NotFound));
    }
}
