using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Services.Deliveries;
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

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] OrderUpdateDTO dto)
    {
        try
        {
            var updated = await Orders.Update(id, dto);
            var response = updated is null
                ? BaseResponse<OrderDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
                : BaseResponse<OrderDTO>.Success(updated, "Updated successfully.");
            return StatusCode(response.StateCode, response);
        }
        catch (BoxyApiException ex)
        {
            var response = BaseResponse<OrderDTO>.Fail(ex.Message, StatusCodes.Status502BadGateway);
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<OrderDTO>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }
}
