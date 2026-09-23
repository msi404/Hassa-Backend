using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/payments")]
[Authorize]
[SwaggerGroup("dashboard")]
public sealed class PaymentGatewayController(IPaymentGatewayService paymentGatewayService) : ControllerBase
{
    [HttpPost("initiate")]
    public async Task<IActionResult> Initiate([FromBody] InitiatePaymentDto dto, CancellationToken cancellationToken)
    {
        try
        {
            var result = await paymentGatewayService.InitiatePaymentAsync(
                dto.OrderId,
                dto.Provider,
                dto.AppChannel,
                dto.PaymentMethodId,
                dto.SavePaymentMethod,
                cancellationToken);

            // A provider that refuses to start the payment returns no redirect URL; reporting that
            // as a success leaves the caller with an empty redirectUrl and no reason for it.
            var response = result.Status == PaymentStatus.Failed
                ? new BaseResponse<PaymentInitiationResponse>
                {
                    StateCode = StatusCodes.Status502BadGateway,
                    IsSuccess = false,
                    Message = result.Error ?? "The payment provider did not return a payment URL.",
                    Data = result
                }
                : BaseResponse<PaymentInitiationResponse>.Success(result, "Payment initiated.");

            return StatusCode(response.StateCode, response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpGet("{paymentId:guid}/verify")]
    public async Task<IActionResult> Verify(Guid paymentId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await paymentGatewayService.VerifyPaymentAsync(paymentId, cancellationToken);
            var response = BaseResponse<PaymentVerificationResult>.Success(result);
            return StatusCode(response.StateCode, response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpGet("callback/zaincash")]
    [AllowAnonymous]
    public async Task<IActionResult> ZainCashCallback([FromQuery] string token, CancellationToken cancellationToken)
    {
        var data = new PaymentCallbackData
        {
            Query = new Dictionary<string, string> { ["token"] = token ?? string.Empty }
        };

        var result = await paymentGatewayService.HandleCallbackAsync(PaymentProvider.ZainCash, data, cancellationToken);
        var response = BaseResponse<PaymentVerificationResult>.Success(ToAnonymousResult(result));
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("callback/tabadul")]
    [AllowAnonymous]
    public async Task<IActionResult> TabadulCallback([FromQuery] string? orderId, [FromQuery] string? mdOrder, CancellationToken cancellationToken)
    {
        var data = new PaymentCallbackData
        {
            Query = new Dictionary<string, string>
            {
                ["orderId"] = orderId ?? string.Empty,
                ["mdOrder"] = mdOrder ?? string.Empty
            }
        };

        var result = await paymentGatewayService.HandleCallbackAsync(PaymentProvider.Tabadul, data, cancellationToken);
        var response = BaseResponse<PaymentVerificationResult>.Success(ToAnonymousResult(result));
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("callback/qicard")]
    [AllowAnonymous]
    public async Task<IActionResult> QiCardCallback(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);

        var data = new PaymentCallbackData
        {
            RawBody = body,
            Headers = new Dictionary<string, string>
            {
                ["X-Signature"] = Request.Headers["X-Signature"].ToString()
            }
        };
        await paymentGatewayService.HandleCallbackAsync(PaymentProvider.QiCard, data, cancellationToken);

        return Ok();
    }

    // The callback endpoints are anonymous, so only the outcome goes back to the caller - never
    // the card binding token, card details, or raw provider body (H-42). The full result has
    // already been applied to the payment server-side.
    private static PaymentVerificationResult ToAnonymousResult(PaymentVerificationResult result) => new()
    {
        Status = result.Status,
        ProviderReference = result.ProviderReference,
        Error = result.Error,
        ErrorCode = result.ErrorCode
    };
}
