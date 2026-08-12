using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[SwaggerGroup("app")]
public sealed class ProfileController(IProfileService profileService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId();
        if (!userId.HasValue)
        {
            var unauthorized = BaseResponse<ProfileDTO>.Fail("Unable to resolve the current user.", StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var result = await profileService.GetAsync(userId.Value, cancellationToken);
        return StatusCode(result.StateCode, result);
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] ProfileUpdateDTO dto, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId();
        if (!userId.HasValue)
        {
            var unauthorized = BaseResponse<ProfileDTO>.Fail("Unable to resolve the current user.", StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var result = await profileService.UpdateAsync(userId.Value, dto, cancellationToken);
        return StatusCode(result.StateCode, result);
    }

    [HttpPut("photo")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UpdatePhoto(IFormFile file, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId();
        if (!userId.HasValue)
        {
            var unauthorized = BaseResponse<ProfileDTO>.Fail("Unable to resolve the current user.", StatusCodes.Status401Unauthorized);
            return StatusCode(unauthorized.StateCode, unauthorized);
        }

        var result = await profileService.UpdatePhotoAsync(userId.Value, file, cancellationToken);
        return StatusCode(result.StateCode, result);
    }
}
