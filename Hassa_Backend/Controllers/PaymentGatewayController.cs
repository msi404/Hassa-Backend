using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/payments")]
[SwaggerGroup("dashboard")]
public sealed class PaymentGatewayController(IPaymentGatewayService paymentGatewayService) : ControllerBase
{
    [HttpPost("initiate")]
    public async Task<IActionResult> Initiate([FromBody] InitiatePaymentDto dto, CancellationToken cancellationToken)
    {
        var result = await paymentGatewayService.InitiatePaymentAsync(dto.OrderId, dto.Provider, cancellationToken);

        // A provider that refuses to start the payment returns no redirect URL; reporting that
        // as a success leaves the caller with an empty redirectUrl and no reason for it.
        var response = result.Status == PaymentStatus.Failed
            ? BaseResponse<PaymentInitiationResponse>.Fail(
                result.Error ?? "The payment provider did not return a payment URL.",
                StatusCodes.Status502BadGateway)
            : BaseResponse<PaymentInitiationResponse>.Success(result, "Payment initiated.");

        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{paymentId:guid}/verify")]
    public async Task<IActionResult> Verify(Guid paymentId, CancellationToken cancellationToken)
    {
        var result = await paymentGatewayService.VerifyPaymentAsync(paymentId, cancellationToken);
        var response = BaseResponse<PaymentVerificationResult>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("callback/zaincash")]
    public async Task<IActionResult> ZainCashCallback([FromQuery] string token, CancellationToken cancellationToken)
    {
        var data = new PaymentCallbackData
        {
            Query = new Dictionary<string, string> { ["token"] = token ?? string.Empty }
        };

        var result = await paymentGatewayService.HandleCallbackAsync(PaymentProvider.ZainCash, data, cancellationToken);
        var response = BaseResponse<PaymentVerificationResult>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("callback/tabadul")]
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
        var response = BaseResponse<PaymentVerificationResult>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("callback/qicard")]
    public async Task<IActionResult> QiCardCallback(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);

        var data = new PaymentCallbackData { RawBody = body };
        await paymentGatewayService.HandleCallbackAsync(PaymentProvider.QiCard, data, cancellationToken);

        return Ok();
    }
}
