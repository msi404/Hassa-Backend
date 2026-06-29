using FreeMediator;
using Hassa_Backend.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[Route("api/products")]
[ApiController]
public class ProductsController(ISender sender) : ControllerBase
{
    [HttpGet(Name = "GetAllProducts")]
    public async Task<IActionResult> GetProducts()
    {
        try
        {
            var products = await sender.Send(new GetProductsQuery(TrackChanges: false));
            return Ok(products);
        }
        catch
        {
            return StatusCode(500, "Internal server error");
        }
    }
}