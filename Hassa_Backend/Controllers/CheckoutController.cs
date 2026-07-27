using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[SwaggerGroup("app")]
public sealed class CheckoutController(ICheckoutService checkout, IFulfillmentService fulfillment) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await checkout.CheckoutAsync(request, cancellationToken);
            var response = BaseResponse<CheckoutResponse>.Success(result, "Checkout completed.");
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<CheckoutResponse>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm([FromBody] ConfirmPaymentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await fulfillment.ConfirmAndFulfillAsync(request.PaymentId, cancellationToken);
            var response = BaseResponse<FulfillmentResponse>.Success(result, "Payment confirmed.");
            return StatusCode(response.StateCode, response);
        }
        catch (Exception ex) when (ex is InvalidOperationException or LikeCardApiException)
        {
            var response = BaseResponse<FulfillmentResponse>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }
}
