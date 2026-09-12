using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/cash-payments")]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class CashPaymentsController(CashCollectionService service) : ControllerBase
{
    [HttpPost("{paymentId:guid}/collect")]
    public async Task<IActionResult> Collect(Guid paymentId, [FromBody] CashCollectionRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(BaseResponse<PaymentDTO>.Success(
                await service.RecordAsync(paymentId, request, cancellationToken), "Cash collection recorded."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(BaseResponse<PaymentDTO>.Fail(ex.Message, StatusCodes.Status400BadRequest));
        }
    }
}
