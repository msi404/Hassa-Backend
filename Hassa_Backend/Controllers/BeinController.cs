using Hassa_Backend.ActionFilters;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.BeinConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/bein")]
[Authorize]
[SwaggerGroup("app")]
public sealed class BeinController(IBeinConnectService beinConnectService) : ControllerBase
{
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

    [HttpPost("activate")]
    public async Task<IActionResult> Activate(
        [FromBody] BeinActivationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await beinConnectService.ActivateAsync(request, cancellationToken);
            var message = result.AlreadyActivated
                ? "The BeIN Connect subscription was already activated."
                : "BeIN Connect subscription activated successfully.";
            var response = BaseResponse<BeinActivationResult>.Success(result, message);
            return StatusCode(response.StateCode, response);
        }
        catch (ResourceNotFoundException ex)
        {
            var response = BaseResponse<BeinActivationResult>.Fail(
                ex.Message,
                StatusCodes.Status404NotFound);
            return StatusCode(response.StateCode, response);
        }
        catch (BeinConnectApiException ex)
        {
            var response = BaseResponse<BeinActivationResult>.Fail(
                ex.Message,
                StatusCodes.Status502BadGateway);
            return StatusCode(response.StateCode, response);
        }
        catch (InvalidOperationException ex)
        {
            var response = BaseResponse<BeinActivationResult>.Fail(
                ex.Message,
                StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }
}
