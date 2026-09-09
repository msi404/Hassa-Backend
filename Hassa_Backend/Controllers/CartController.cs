using Hassa_Backend.ActionFilters;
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
public sealed class CartController(ICartService cart) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var dto = await cart.GetCartAsync(cancellationToken);
        var response = BaseResponse<OrderDTO?>.Success(dto);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem([FromBody] AddCartItemDTO dto, CancellationToken cancellationToken)
    {
        var updated = await cart.AddItemAsync(dto, cancellationToken);
        var response = BaseResponse<OrderDTO>.Success(updated, "Item added to cart.");
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("offers/{offerId:guid}")]
    public async Task<IActionResult> AddOffer(Guid offerId, CancellationToken cancellationToken)
    {
        var updated = await cart.AddOfferAsync(offerId, cancellationToken);
        var response = BaseResponse<OrderDTO>.Success(updated, "Offer added to cart.");
        return StatusCode(response.StateCode, response);
    }

    [HttpPut("items/{itemId:guid}")]
    public async Task<IActionResult> UpdateItem(Guid itemId, [FromBody] UpdateCartItemDTO dto, CancellationToken cancellationToken)
    {
        var updated = await cart.UpdateItemAsync(itemId, dto.Quantity, cancellationToken);
        var response = BaseResponse<OrderDTO?>.Success(updated, "Cart updated.");
        return StatusCode(response.StateCode, response);
    }

    [HttpDelete("items/{itemId:guid}")]
    public async Task<IActionResult> RemoveItem(Guid itemId, CancellationToken cancellationToken)
    {
        var updated = await cart.RemoveItemAsync(itemId, cancellationToken);
        var response = BaseResponse<OrderDTO?>.Success(updated, "Item removed from cart.");
        return StatusCode(response.StateCode, response);
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        var updated = await cart.ClearAsync(cancellationToken);
        var response = BaseResponse<OrderDTO?>.Success(updated, "Cart cleared.");
        return StatusCode(response.StateCode, response);
    }
}
