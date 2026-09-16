using Hassa_Backend.ActionFilters;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.BeinConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/bein")]
[Authorize]
[SwaggerGroup("app")]
public sealed class BeinController(IBeinConnectService beinConnectService) : ControllerBase
{
    /// <summary>Returns the signed-in user's paid, unclaimed subscriptions, or data: false when none exist.</summary>
    [HttpGet("subscriptions/unclaimed")]
    [ProducesResponseType(typeof(BaseResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnclaimedSubscriptions(CancellationToken cancellationToken)
    {
        var subscriptions = await beinConnectService.GetUnclaimedSubscriptionsAsync(cancellationToken);
        return Ok(BaseResponse<object>.Success(subscriptions.Count == 0 ? false : subscriptions));
    }

    [HttpGet("provinces")]
    public async Task<IActionResult> GetProvinces(CancellationToken cancellationToken)
    {
        try
        {
            var provinces = await beinConnectService.GetProvincesAsync(cancellationToken);
            var response = BaseResponse<IReadOnlyList<BeinProvince>>.Success(provinces);
            return StatusCode(response.StateCode, response);
        }
        catch (BeinConnectApiException ex)
        {
            var response = BaseResponse<IReadOnlyList<BeinProvince>>.Fail(
                ex.Message,
                StatusCodes.Status502BadGateway);
            return StatusCode(response.StateCode, response);
        }
    }

    /// <summary>Verifies the phone OTP and returns a short-lived proof for the subscription PUT.</summary>
    [HttpPost("subscriptions/{orderItemId:guid}/otp/verify")]
    [EnableRateLimiting("authentication")]
    [ProducesResponseType(typeof(BaseResponse<BeinOtpVerificationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(BaseResponse<BeinOtpVerificationResult>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(BaseResponse<BeinOtpVerificationResult>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> VerifySubscriptionOtp(
        Guid orderItemId,
        [FromBody] BeinOtpVerificationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await beinConnectService.VerifySubscriptionOtpAsync(orderItemId, request, cancellationToken);
            return Ok(BaseResponse<BeinOtpVerificationResult>.Success(
                result, "Phone verified. Submit verification_token with the subscription PUT to activate."));
        }
        catch (ResourceNotFoundException ex)
        {
            return NotFound(BaseResponse<BeinOtpVerificationResult>.Fail(ex.Message, StatusCodes.Status404NotFound));
        }
        catch (BeinOtpException ex)
        {
            return StatusCode(ex.StatusCode, BaseResponse<BeinOtpVerificationResult>.Fail(ex.Message, ex.StatusCode));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(BaseResponse<BeinOtpVerificationResult>.Fail(ex.Message, StatusCodes.Status400BadRequest));
        }
    }

    [HttpPut("subscriptions/{orderItemId:guid}")]
    [EnableRateLimiting("authentication")]
    [ProducesResponseType(typeof(BaseResponse<BeinSubscriptionUpdateResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(BaseResponse<BeinSubscriptionUpdateResult>), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> UpdateSubscription(
        Guid orderItemId,
        [FromBody] BeinSubscriptionUpdateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await beinConnectService.UpdateSubscriptionAsync(
                orderItemId,
                request,
                cancellationToken);
            var response = BaseResponse<BeinSubscriptionUpdateResult>.Success(
                result,
                result.RequiresOtp
                    ? "Verification code sent. Verify it using the subscription OTP endpoint, then submit verification_token to activate."
                    : "BeIN Connect customer information saved and subscription activated.",
                result.RequiresOtp ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
            return StatusCode(response.StateCode, response);
        }
        catch (ResourceNotFoundException ex)
        {
            var response = BaseResponse<BeinSubscriptionUpdateResult>.Fail(
                ex.Message,
                StatusCodes.Status404NotFound);
            return StatusCode(response.StateCode, response);
        }
        catch (BeinConnectApiException ex)
        {
            var response = BaseResponse<BeinSubscriptionUpdateResult>.Fail(
                ex.Message,
                StatusCodes.Status502BadGateway);
            return StatusCode(response.StateCode, response);
        }
        catch (BeinOtpException ex)
        {
            var response = BaseResponse<BeinSubscriptionUpdateResult>.Fail(ex.Message, ex.StatusCode);
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<BeinSubscriptionUpdateResult>.Fail(
                ex.Message,
                StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }
}
