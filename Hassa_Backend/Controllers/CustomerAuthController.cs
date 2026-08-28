using Microsoft.AspNetCore.Mvc;
using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace Hassa_Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    [EnableRateLimiting("authentication")]
    public class CustomerAuthController : ControllerBase
    {
        private readonly ICustomerAuthServices _services;
        public CustomerAuthController(ICustomerAuthServices services)
        {
            _services = services;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] CustomerLoginRequest form)
        {
            var result = await _services.Login(form.PhoneNumber, form.OtpChannel);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("login/verify")]
        public async Task<IActionResult> LoginVerify([FromBody] CustomerLogin dto)
        {
            var result = await _services.LoginVerify(dto);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] CustomerRegistration dto)
        {
            var result = await _services.Register(dto);
            return StatusCode(result.StateCode, result);
        }
    }
}
