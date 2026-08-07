using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("dashboard")]
public sealed class ClientAddressesController(IServiceManger services)
    : CrudControllerBase<ClientAddressDTO, ClientAddressCreateDTO, ClientAddressUpdateDTO, ClientAddressFilterDTO>(services.ClientAddressService)
{
    [HttpGet("my-addresses")]
    [Authorize]
    [SwaggerGroup("app")]
    public async Task<IActionResult> GetMyAddresses(CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId();
        if (!userId.HasValue)
        {
            var unauthorized = BaseResponse<IReadOnlyList<ClientAddressDTO>>.Fail(
                "Unable to resolve the current user.",
                StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var addresses = await services.ClientAddressService.GetForUserAsync(userId.Value, cancellationToken);
        var response = BaseResponse<IReadOnlyList<ClientAddressDTO>>.Success(addresses);
        return StatusCode(response.StateCode, response);
    }
}
