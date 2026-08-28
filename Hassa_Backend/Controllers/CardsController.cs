using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services;
using Hassa_Backend.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[Route("api/[controller]")]
[ApiController]
[SwaggerGroup("dashboard")]
[Authorize(Policy = AuthorizationPolicies.ProviderOperations)]
public sealed class CardsController(ICardsService cardsService) : ControllerBase
{
    private readonly ICardsService _cardsService = cardsService;

    [HttpGet("cards")]
    public async Task<IActionResult> GetCards(CancellationToken cancellationToken)
    {
        var data = await _cardsService.GetCardsAsync(cancellationToken);
        var response = BaseResponse<object>.Success(data);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("wallet-balance")]
    public async Task<IActionResult> GetWalletBalance(CancellationToken cancellationToken)
    {
        var data = await _cardsService.GetWalletBalanceAsync(cancellationToken);
        var response = BaseResponse<object>.Success(data);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("transactions")]
    public async Task<IActionResult> GetTransactions(CancellationToken cancellationToken)
    {
        var data = await _cardsService.GetTransactionsAsync(cancellationToken);
        var response = BaseResponse<object>.Success(data);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("hold")]
    public async Task<IActionResult> HoldCard([FromForm] string companyCardTypeId, CancellationToken cancellationToken)
    {
        var result = await _cardsService.HoldCardAsync(companyCardTypeId, cancellationToken);
        var response = BaseResponse<object>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("purchase")]
    public async Task<IActionResult> Purchase([FromForm] string hold_id, CancellationToken cancellationToken)
    {
        var result = await _cardsService.PurchaseCardAsync(hold_id, cancellationToken);
        var response = BaseResponse<object>.Success(result);
        return StatusCode(response.StateCode, response);
    }
}
