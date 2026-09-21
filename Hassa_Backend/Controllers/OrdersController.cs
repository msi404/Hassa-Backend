using Asp.Versioning;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.UserManagment;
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
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    [ProducesResponseType(typeof(BaseResponse<PagedList<OrderDTO>>), StatusCodes.Status200OK)]
    [EndpointDescription("Requires orders.getall. From/To are inclusive Baghdad order-creation dates; OrderStatus is an alias of Status. " +
        "PaymentType uses the current linked payment and DeliveryStatus the linked delivery, with the same rules as dashboard/summary. " +
        "All supplied filters intersect. Existing StartDate/EndDate timestamp filters remain supported. " +
        "Use PageNumber=1&PageSize=6&SortByDate=0 for the six newest matching orders. " +
        "The response schema describes full items; Fields can select a subset of their properties.")]
    public async Task<IActionResult> GetAll([FromQuery] OrderFilterDTO filter)
    {
        try
        {
            var result = await Orders.GetAll(filter);
            var response = BaseResponse<PagedList<object>>.Success(result);
            return StatusCode(response.StateCode, response);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(BaseResponse<PagedList<object>>.Fail(ex.Message));
        }
    }

    [HttpGet("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
    public async Task<IActionResult> GetById(Guid id)
    {
        // The permission check above only proves the caller may use this action at all, not that
        // they own this specific order. Dashboard staff (Admin/SuperAdmin) can look up any order;
        // everyone else is scoped to their own, same as GetMyOrder.
        var isElevated = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.SuperAdmin);

        OrderDTO? dto;
        if (isElevated)
        {
            dto = await Orders.GetById(id);
        }
        else
        {
            var userId = CurrentUser.GetUserId();
            dto = userId.HasValue ? await Orders.GetForUserAsync(userId.Value, id) : null;
        }

        var response = dto is null
            ? BaseResponse<OrderDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<OrderDTO>.Success(dto);
        return StatusCode(response.StateCode, response);
    }

    [HttpPut("{id:guid}")]
    [Authorize]
    [ServiceFilter(typeof(DynamicAuthActionFilter))]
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
    public async Task<IActionResult> GetMyOrders(
        [FromQuery] OrderFilterDTO filter,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId();
        if (!userId.HasValue)
        {
            var unauthorized = BaseResponse<PagedList<object>>.Fail(
                "Unable to resolve the current user.",
                StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var orders = await Orders.GetAllForUserAsync(userId.Value, filter, cancellationToken);

        // CardIssuance.Id is exposed as CardId by the safe summary DTO. The serial remains hidden
        // until the owner calls the dedicated reveal endpoint for that card.
        foreach (var order in orders.Items)
        {
            if (!order.Id.HasValue)
                continue;

            order.Cards = (await fulfillment.GetCardsForOrderAsync(order.Id.Value, cancellationToken))
                .ToList();
        }

        var shapedItems = orders.Items.ShapeData(filter.Fields).ToList();
        var result = new PagedList<object>(
            shapedItems,
            orders.PageNumber,
            orders.PageSize,
            orders.TotalCount);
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

    [HttpPost("my-orders/{orderId:guid}/cards/{cardId:guid}/reveal")]
    [Authorize]
    [SwaggerGroup("app")]
    public async Task<IActionResult> RevealCard(Guid orderId, Guid cardId, CancellationToken cancellationToken)
    {
        try
        {
            var card = await fulfillment.RevealCardAsync(orderId, cardId, cancellationToken);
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
