using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
[SwaggerWriteGroup("dashboard")]
public sealed class PlatformsController(IServiceManger services)
    : CrudControllerBase<PlatformDTO, PlatformCreateDTO, PlatformUpdateDTO, PlatformFilterDTO>(services.PlatformService)
{
    [HttpGet("Parants")]
    public async Task<IActionResult> GetAllParants([FromQuery] BaseFilter filter)
    {
        var platforms = await services.PlatformService.GetParantPlatform(filter);

        return Ok(platforms);
    }[HttpGet("leaf")]
    public async Task<IActionResult> GetAllLeaf([FromQuery] BaseFilter filter)
    {
        var platforms = await services.PlatformService.GetLeafPlatform(filter);

        return Ok(platforms);
    }
}
