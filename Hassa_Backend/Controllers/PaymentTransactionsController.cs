using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class PaymentTransactionsController(IServiceManger services) : ControllerBase
{
    private IPaymentTransactionService Transactions => services.PaymentTransactionService;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] PaymentTransactionFilterDTO filter)
    {
        var result = await Transactions.GetAll(filter);
        var response = BaseResponse<PagedList<object>>.Success(result);
        return StatusCode(response.StateCode, response);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var dto = await Transactions.GetById(id);
        var response = dto is null
            ? BaseResponse<PaymentTransactionDTO>.Fail("Resource not found.", StatusCodes.Status404NotFound)
            : BaseResponse<PaymentTransactionDTO>.Success(dto);
        return StatusCode(response.StateCode, response);
    }
}
