using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[SwaggerGroup("app", "dashboard")]
public sealed class OrdersController(IServiceManger services) : ControllerBase
{
    private IOrderService Orders => services.OrderService;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] OrderFilterDTO filter)
    {
        var result = await Orders.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var dto = await Orders.GetById(id);
        var response = dto is null
            ? BaseResponse<OrderDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<OrderDTO>.Success(dto);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] OrderCreateDTO dto)
    {
        var created = await Orders.Create(dto);
        var response = BaseResponse<OrderDTO>.Success(created, "Created successfully.");
        return StatusCode(response.StateCode, response);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] OrderUpdateDTO dto)
    {
        var updated = await Orders.Update(id, dto);
        var response = updated is null
            ? BaseResponse<OrderDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<OrderDTO>.Success(updated, "Updated successfully.");
        return StatusCode(response.StateCode, response);
    }
}
