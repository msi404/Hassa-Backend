using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Accounting;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Accounting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/accounting")]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class AccountingController(AccountingService service) : ControllerBase
{
    /// <summary>Paid-order sales totals by currency; defaults to the current Baghdad month to date.</summary>
    [HttpGet("summary")]
    public Task<ActionResult<BaseResponse<AccountingSummaryDTO>>> GetSummary(
        [FromQuery] AccountingFilterDTO filter, CancellationToken cancellationToken)
        => Respond(() => service.GetSummaryAsync(filter, cancellationToken));

    /// <summary>Daily or monthly paid-order sales, including empty periods for the selected currency.</summary>
    [HttpGet("sales")]
    public Task<ActionResult<BaseResponse<AccountingSalesDTO>>> GetSales(
        [FromQuery] AccountingSalesFilterDTO filter, CancellationToken cancellationToken)
        => Respond(() => service.GetSalesAsync(filter, cancellationToken));

    /// <summary>Paginated currently paid orders, filtered by their first successful payment date.</summary>
    [HttpGet("paid-orders")]
    public Task<ActionResult<BaseResponse<AccountingPaidOrdersDTO>>> GetPaidOrders(
        [FromQuery] AccountingPaidOrdersFilterDTO filter, CancellationToken cancellationToken)
        => Respond(() => service.GetPaidOrdersAsync(filter, cancellationToken));

    /// <summary>Current catalog availability and stocktaking data readiness; product counts are not stock units.</summary>
    [HttpGet("inventory")]
    public Task<ActionResult<BaseResponse<AccountingInventoryDTO>>> GetInventory(
        [FromQuery] AccountingInventoryFilterDTO filter, CancellationToken cancellationToken)
        => Respond(() => service.GetInventoryAsync(filter, cancellationToken));

    private async Task<ActionResult<BaseResponse<T>>> Respond<T>(Func<Task<T>> action)
    {
        try { return Ok(BaseResponse<T>.Success(await action())); }
        catch (ArgumentException ex) { return BadRequest(BaseResponse<T>.Fail(ex.Message)); }
    }

    /// <summary>Dashboard order details with customer, items, catalog, payments, delivery and fulfillment records.</summary>
    [HttpGet("orders/{id:guid}")]
    public async Task<ActionResult<BaseResponse<DashboardOrderDetailsDTO>>> GetOrderDetails(
        Guid id, CancellationToken cancellationToken)
    {
        var detail = await service.GetOrderDetailsAsync(id, cancellationToken);
        return detail is null
            ? NotFound(BaseResponse<DashboardOrderDetailsDTO>.Fail("Order was not found.", StatusCodes.Status404NotFound))
            : Ok(BaseResponse<DashboardOrderDetailsDTO>.Success(detail));
    }
}
