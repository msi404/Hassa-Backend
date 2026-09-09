using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[SwaggerGroup("app")]
public sealed class UserPaymentMethodsController(
    IUserPaymentMethodService service,
    IPaymentGatewayService paymentGatewayService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<UserPaymentMethodDTO>> GetMine(CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");

        var methods = await service.GetForUserAsync(userId, cancellationToken);
        var response = BaseResponse<IReadOnlyList<UserPaymentMethodDTO>>.Success(methods);
        return StatusCode(response.StateCode, response);
    }

    /// Starts a "save this card, don't charge anything" flow - follow the returned redirect,
    /// the saved method appears in GetMine once the provider confirms it (webhook/verify).
    [HttpPost("tokenize")]
    public async Task<IActionResult> Tokenize([FromBody] TokenizeRequestDto dto, CancellationToken cancellationToken)
    {
        try
        {
            var userId = CurrentUser.GetUserId()
                ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");

            var result = await paymentGatewayService.InitiateTokenizationAsync(userId, dto.Provider, dto.ReturnUrl, cancellationToken);

            var response = result.Status == UserPaymentMethodStatus.Failed
                ? new BaseResponse<TokenizationInitiationResponse>
                {
                    StateCode = StatusCodes.Status502BadGateway,
                    IsSuccess = false,
                    Message = result.Error ?? "The payment provider did not return a redirect URL.",
                    Data = result
                }
                : BaseResponse<TokenizationInitiationResponse>.Success(result, "Tokenization initiated.");

            return StatusCode(response.StateCode, response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<TokenizationInitiationResponse>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }

    /// Returns locally known setup state without contacting the provider.
    [HttpGet("{id:guid}/status")]
    public async Task<IActionResult> GetStatus(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var userId = CurrentUser.GetUserId()
                ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");
            var status = await service.GetStatusAsync(userId, id, cancellationToken);
            var response = BaseResponse<UserPaymentMethodStatusDTO>.Success(status);
            return StatusCode(response.StateCode, response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<UserPaymentMethodStatusDTO>.Fail(ex.Message, StatusCodes.Status404NotFound);
            return StatusCode(response.StateCode, response);
        }
    }

    /// Re-checks QiCard/another capable provider and activates the same UserPaymentMethods row.
    /// The frontend should call this after the provider redirects back; webhooks and background
    /// reconciliation remain fallback completion paths.
    [HttpPost("{id:guid}/verify")]
    public async Task<IActionResult> Verify(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var userId = CurrentUser.GetUserId()
                ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");
            var status = await paymentGatewayService.VerifyPaymentMethodAsync(userId, id, cancellationToken);
            var response = BaseResponse<UserPaymentMethodStatusDTO>.Success(status, "Payment method setup verified.");
            return StatusCode(response.StateCode, response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<UserPaymentMethodStatusDTO>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
        catch (HttpRequestException)
        {
            var response = BaseResponse<UserPaymentMethodStatusDTO>.Fail(
                "The payment provider could not be reached.",
                StatusCodes.Status502BadGateway);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpPut("{id:guid}/default")]
    public async Task<IActionResult> SetDefault(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var userId = CurrentUser.GetUserId()
                ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");

            await service.SetDefaultAsync(userId, id, cancellationToken);
            var response = BaseResponse<object?>.Success(null, "Default payment method updated.");
            return StatusCode(response.StateCode, response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<object?>.Fail(ex.Message, StatusCodes.Status404NotFound);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var userId = CurrentUser.GetUserId()
                ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");

            await service.DeleteAsync(userId, id, cancellationToken);
            var response = BaseResponse<object?>.Success(null, "Payment method removed.");
            return StatusCode(response.StateCode, response);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<object?>.Fail(ex.Message, StatusCodes.Status404NotFound);
            return StatusCode(response.StateCode, response);
        }
    }
}
