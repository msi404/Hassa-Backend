using FreeMediator;
using Hassa_Backend.Commands;
using Hassa_Backend.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[Route("api/authentication")]
[ApiController]
public class AuthenticationController(ISender sender) : ControllerBase
{
    [HttpPost(Name = "Create User")]
    public async Task<IActionResult> RegisterUser([FromBody] UserForRegistrationDto userForRegistrationDto)
    {
        var result = await sender.Send(new CreateUserCommand(userForRegistrationDto));
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.TryAddModelError(error.Code, error.Description);
            }

            return BadRequest(ModelState);
        }

        return StatusCode(201);
    }
}