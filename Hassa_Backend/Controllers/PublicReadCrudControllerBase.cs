using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

/// <summary>
/// Keeps catalog/location reads public while all inherited writes remain protected by the
/// dashboard policy declared on <see cref="CrudControllerBase{TDto,TCreateDto,TUpdateDto,TFilterDto}"/>.
/// </summary>
public abstract class PublicReadCrudControllerBase<TDto, TCreateDto, TUpdateDto, TFilterDto>(
    IServiceBase<TDto, TCreateDto, TUpdateDto, TFilterDto> service)
    : CrudControllerBase<TDto, TCreateDto, TUpdateDto, TFilterDto>(service)
{
    [HttpGet]
    [AllowAnonymous]
    public override async Task<IActionResult> GetAll([FromQuery] TFilterDto filter)
    {
        var result = await Service.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public override async Task<IActionResult> GetById(Guid id)
    {
        var dto = await Service.GetById(id);
        var response = dto is null
            ? BaseResponse<TDto>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<TDto>.Success(dto);
        return StatusCode(response.StateCode, response);
    }
}
