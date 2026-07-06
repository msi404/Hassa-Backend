using FreeMediator;
using Hassa_Backend.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[Route("api/orders")]
[ApiController]
public class OrdersController(ISender sender) : ControllerBase
{
    
    [HttpGet(Name = "GetAllOrders")]
    public async Task<IActionResult> GetOrders()
    {
        try
        {
            var products = await sender.Send(new GetOrdersQuery(TrackChanges: false));
            return Ok(products);
        }
        catch
        {
            return StatusCode(500, "Internal server error");
        }
    }
}