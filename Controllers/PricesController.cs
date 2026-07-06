using FreeMediator;
using Hassa_Backend.Queries;
using Hassa_Backend.RequestFeatures;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[Route("api/prices")]
[ApiController]
public class Prices(ISender sender) : ControllerBase
{
    
    [HttpGet(Name = "GetAllPrices")]
    public async Task<IActionResult> GetPrices([FromQuery] PricingParameters pricingParameters)
    {
        try
        {
            var response = await sender.Send(new GetPricesQuery(PricingParameters: pricingParameters,TrackChanges: false));
            return Ok(response);
        }
        catch
        {
            return StatusCode(500, "Internal server error");
        }
    }
}