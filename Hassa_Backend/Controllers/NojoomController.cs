using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[Route("api/[controller]")]
[ApiController]
[SwaggerGroup("dashboard")]
public sealed class NojoomController(INojoomService nojoomService) : ControllerBase
{
    private readonly INojoomService _nojoomService = nojoomService;

    [HttpPost("cards")]
    public async Task<IActionResult> GetCards(CancellationToken cancellationToken)
    {
        var data = await _nojoomService.GetCardsAsync(cancellationToken);
        var response = BaseResponse<object>.Success(data);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("wallet-balance")]
    public async Task<IActionResult> GetWalletBalance(CancellationToken cancellationToken)
    {
        var data = await _nojoomService.GetWalletBalanceAsync(cancellationToken);
        var response = BaseResponse<object>.Success(data);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("transactions")]
    public async Task<IActionResult> GetTransactions(CancellationToken cancellationToken)
    {
        var data = await _nojoomService.GetTransactionsAsync(cancellationToken);
        var response = BaseResponse<object>.Success(data);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("hold")]
    public async Task<IActionResult> HoldCard([FromForm] string companyCardTypeId, CancellationToken cancellationToken)
    {
        var result = await _nojoomService.HoldCardAsync(companyCardTypeId, cancellationToken);
        var response = BaseResponse<object>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpPost("purchase")]
    public async Task<IActionResult> Purchase([FromForm] string hold_id, CancellationToken cancellationToken)
    {
        var result = await _nojoomService.PurchaseCardAsync(hold_id, cancellationToken);
        var response = BaseResponse<object>.Success(result);
        return StatusCode(response.StateCode, response);
    }
}
