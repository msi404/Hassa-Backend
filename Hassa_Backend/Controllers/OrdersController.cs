using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Fulfillment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[SwaggerGroup("app", "dashboard")]
public sealed class OrdersController(IServiceManger services, IFulfillmentService fulfillment) : ControllerBase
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

    [HttpGet("my-orders")]
    [Authorize]
    [SwaggerGroup("app")]
    public async Task<IActionResult> GetMyOrders([FromQuery] OrderFilterDTO filter)
    {
        var userId = CurrentUser.GetUserId();
        if (!userId.HasValue)
        {
            var unauthorized = BaseResponse<PagedList<object>>.Fail(
                "Unable to resolve the current user.",
                StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        // Force-scope to the caller regardless of what the client passed - a customer must never
        // be able to page through another user's order history via this filter.
        filter.UserId = userId.Value;

        var result = await Orders.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("my-orders/{id:guid}")]
    [Authorize]
    [SwaggerGroup("app")]
    public async Task<IActionResult> GetMyOrder(Guid id, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId();
        if (!userId.HasValue)
        {
            var unauthorized = BaseResponse<OrderHistoryDetailDTO>.Fail(
                "Unable to resolve the current user.",
                StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var order = await services.OrderService.GetForUserAsync(userId.Value, id, cancellationToken);
        if (order is null)
        {
            var notFound = BaseResponse<OrderHistoryDetailDTO>.Fail("Order was not found.", StatusCodes.Status404NotFound);
            return StatusCode(notFound.StateCode, notFound);
        }

        var cards = await fulfillment.GetCardsForOrderAsync(id, cancellationToken);
        var detail = new OrderHistoryDetailDTO { Order = order, Cards = cards.ToList() };
        var response = BaseResponse<OrderHistoryDetailDTO>.Success(detail);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("my-orders/{orderId:guid}/cards/{cardIssuanceId:guid}/reveal")]
    [Authorize]
    [SwaggerGroup("app")]
    public async Task<IActionResult> RevealCard(Guid orderId, Guid cardIssuanceId, CancellationToken cancellationToken)
    {
        try
        {
            var card = await fulfillment.RevealCardAsync(orderId, cardIssuanceId, cancellationToken);
            var response = BaseResponse<IssuedCardDTO>.Success(card);
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<IssuedCardDTO>.Fail(ex.Message, StatusCodes.Status404NotFound);
            return StatusCode(response.StateCode, response);
        }
    }
}
