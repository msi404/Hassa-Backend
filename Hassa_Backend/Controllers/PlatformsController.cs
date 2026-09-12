using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
[SwaggerWriteGroup("dashboard")]
public sealed class PlatformsController(IServiceManger services)
    : PublicReadCrudControllerBase<PlatformDTO, PlatformCreateDTO, PlatformUpdateDTO, PlatformFilterDTO>(services.PlatformService)
{
    [HttpGet("Parants")]
    [AllowAnonymous]
    public async Task<IActionResult> GetAllParants([FromQuery] PlatformFilterDTO filter)
    {
        var platforms = await services.PlatformService.GetParantPlatform(filter);

        return Ok(platforms);
    }

    [HttpGet("leaf")]
    [AllowAnonymous]
    public async Task<IActionResult> GetAllLeaf([FromQuery] PlatformFilterDTO filter)
    {
        var platforms = await services.PlatformService.GetLeafPlatform(filter);

        return Ok(platforms);
    }

    /// <summary>Returns only Nojoom subscription products.</summary>
    [HttpGet("nojoom/subscriptions")]
    [AllowAnonymous]
    public Task<IActionResult> GetNojoomSubscriptions([FromQuery] ProductFilterDTO filter)
        => GetNojoomProducts(filter, ProductType.Subscription);

    /// <summary>Returns standard and premium Nojoom device products.</summary>
    [HttpGet("nojoom/devices")]
    [AllowAnonymous]
    public Task<IActionResult> GetNojoomDevices([FromQuery] ProductFilterDTO filter)
        => GetNojoomProducts(filter, ProductType.Device, ProductType.DevicePremium);

    private async Task<IActionResult> GetNojoomProducts(
        ProductFilterDTO filter,
        params ProductType[] productTypes)
    {
        // These routes are intentionally prefiltered. Ignore attempts to override their
        // provider, product types or availability while preserving useful filters such as
        // platformId, paging, sorting and field selection. Only published, in-stock
        // products are ever exposed here.
        filter.Source = [ProductSource.Nojoom];
        filter.ProductType = productTypes;
        filter.IsSubscription = productTypes.Contains(ProductType.Subscription);
        filter.IsPublished = true;
        filter.OutOfStock = false;


        var products = await services.ProductService.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(products);
        return StatusCode(response.StateCode, response);
    }
}
