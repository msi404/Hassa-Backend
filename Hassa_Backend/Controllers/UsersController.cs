using System.Security.Claims;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[Route("api/[controller]")]
[ApiController]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class UsersController(IUserAccountService userAccountService) : ControllerBase
{
    private List<string> CallerRoles => User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] UserAccountFilterDTO filter)
    {
        var result = await userAccountService.GetAllAsync(filter);
        var response = BaseResponse<PagedList<UserAccountDTO>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var response = await userAccountService.GetByIdAsync(id);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UserAccountCreateDTO dto)
    {
        var response = await userAccountService.CreateAsync(dto, CallerRoles);
        return StatusCode(response.StateCode, response);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UserAccountUpdateDTO dto)
    {
        var response = await userAccountService.UpdateAsync(id, dto, CallerRoles);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("{id:guid}/reset-password")]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] ResetUserPasswordDTO dto)
    {
        var response = await userAccountService.ResetPasswordAsync(id, dto, CallerRoles);
        return StatusCode(response.StateCode, response);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var response = await userAccountService.DeactivateAsync(id, CallerRoles);
        return StatusCode(response.StateCode, response);
    }
}
