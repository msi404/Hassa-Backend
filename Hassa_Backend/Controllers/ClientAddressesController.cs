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
    [HttpPost("my-addresses")]
    [Authorize]
    [SwaggerGroup("app")]
    public async Task<IActionResult> CreateMyAddress([FromBody] CreateMyAddressRequest request)
    {
        var user = await CurrentUser.GetAsync();
        if (user is null)
        {
            var unauthorized = BaseResponse<ClientAddressDTO>.Fail(
                "Unable to resolve the current user.",
                StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var created = await services.ClientAddressService.Create(new ClientAddressCreateDTO
        {
            UserId = user.Id,
            SeconderyPhone = request.SeconderyPhone,
            AdressText = request.AdressText,
            AddressPoint = request.AddressPoint,
            ReceiveTime = request.ReceiveTime,
            Lat = request.Lat,
            Lng = request.Lng,
            RegionId = request.RegionId
        });
        var response = BaseResponse<ClientAddressDTO>.Success(
            created,
            "Created successfully.",
            StatusCodes.Status201Created);
        return StatusCode(response.StateCode, response);
    }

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
