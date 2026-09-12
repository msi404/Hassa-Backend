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
[SwaggerGroup("app", "dashboard")]
[SwaggerWriteGroup("dashboard")]
public sealed class ProductsController(IServiceManger services)
    : ControllerBase
{
    private IProductService Products => services.ProductService;

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetAll([FromQuery] ProductFilterDTO filter)
    {
        var result = await Products.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetById(Guid id, [FromQuery] bool? outOfStock)
    {
        var dto = await Products.GetById(id, outOfStock);
        var response = dto is null
            ? BaseResponse<ProductDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<ProductDTO>.Success(dto);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> Create([FromBody] ProductCreateDTO dto)
    {
        var created = await Products.Create(dto);
        var response = BaseResponse<ProductDTO>.Success(
            created,
            "Created successfully.",
            StatusCodes.Status201Created);
        return StatusCode(response.StateCode, response);
    }

    [HttpPut("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> Update(Guid id, [FromBody] ProductUpdateDTO dto)
    {
        var updated = await Products.Update(id, dto);
        var response = updated is null
            ? BaseResponse<ProductDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<ProductDTO>.Success(updated, "Updated successfully.");
        return StatusCode(response.StateCode, response);
    }

    [HttpPatch("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> Patch(Guid id, [FromBody] ProductPatchDTO dto)
    {
        var updated = await Products.Patch(id, dto);
        var response = updated is null
            ? BaseResponse<ProductDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<ProductDTO>.Success(updated, "Updated successfully.");
        return StatusCode(response.StateCode, response);
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> Delete(Guid id)
    {
        var deleted = await Products.Delete(id);
        var response = deleted
            ? BaseResponse<bool>.Success(true, "Deleted successfully.")
            : BaseResponse<bool>.Fail("Resource not found.", StatusCodes.Status404NotFound);
        return StatusCode(response.StateCode, response);
    }
}
