using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[SwaggerGroup("app")]
public sealed class CheckoutController(ICheckoutService checkoutService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId();
        if (userId is null)
        {
            var unauthorized = BaseResponse<CheckoutResponse>.Fail("Unauthorized.", StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var result = await checkoutService.CheckoutAsync(userId.Value, request, cancellationToken);
        var response = BaseResponse<CheckoutResponse>.Success(result, "Checkout completed.");
        return StatusCode(response.StateCode, response);
    }
}
