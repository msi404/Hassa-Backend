using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.DTOs.Dashboard;
using Hassa_Backend.Services.Dashboard;
using Hassa_Backend.Services.Fulfillment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/dashboard")]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class DashboardController(DashboardService service) : ControllerBase
{
    [HttpPost("orders/{orderId:guid}/serials/reveal")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Reveal an order's issued serial codes")]
    [EndpointDescription("Requires dashboard.revealorderserials. Reveals eligible issued cards for an active order, " +
        "including historical plaintext codes. Never initiates fulfillment or saves decrypted values. " +
        "Returns serials=[] when no codes exist and 404 for a missing/deleted order. Unreadable codes have serialCode=null " +
        "and errorCode=SERIAL_UNAVAILABLE. Excludes deleted items/cards, unissued cards, and slots outside the current item quantity. " +
        "Responses must not be cached. Ordinary order details never include the serial values.")]
    [ProducesResponseType(typeof(BaseResponse<DashboardOrderSerialsDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(BaseResponse<DashboardOrderSerialsDTO>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BaseResponse<DashboardOrderSerialsDTO>>> RevealOrderSerials(
        Guid orderId, [FromServices] IFulfillmentService fulfillment, CancellationToken cancellationToken)
    {
        var result = await fulfillment.RevealOrderSerialsForDashboardAsync(orderId, cancellationToken);
        return result is null
            ? NotFound(BaseResponse<DashboardOrderSerialsDTO>.Fail("Order was not found.", StatusCodes.Status404NotFound))
            : Ok(BaseResponse<DashboardOrderSerialsDTO>.Success(result));
    }

    /// <summary>Dashboard totals for all matching orders. Requires dashboard.getsummary.</summary>
    [HttpGet("summary")]
    [EndpointSummary("Home dashboard summary")]
    [EndpointDescription("Requires dashboard.getsummary. All filters intersect on order creation in Asia/Baghdad. " +
        "Missing filters leave totals unrestricted. From/To are inclusive calendar dates. PaymentType uses only the current linked payment; " +
        "DeliveryStatus uses the linked delivery. Soft-deleted orders and linked records are excluded. Paid values use stored order TotalAmount, " +
        "grouped by Currency. Products are distinct product IDs in active order items, not quantities. " +
        "Trend dates include zeros: From..To when both supplied; From..today for From only (one day if From is in the future); " +
        "seven days ending on To for To only; otherwise the last seven Baghdad dates including today. " +
        "Orders without CreatedAt remain in unrestricted totals but cannot enter dated filters or the trend.")]
    [ProducesResponseType(typeof(BaseResponse<DashboardSummaryDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(BaseResponse<DashboardSummaryDTO>), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BaseResponse<DashboardSummaryDTO>>> GetSummary(
        [FromQuery] OrderSelectionFilterDTO filter, CancellationToken cancellationToken)
    {
        try { return Ok(BaseResponse<DashboardSummaryDTO>.Success(await service.GetSummaryAsync(filter, cancellationToken))); }
        catch (ArgumentException ex) { return BadRequest(BaseResponse<DashboardSummaryDTO>.Fail(ex.Message)); }
    }
}
