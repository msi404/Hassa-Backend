using Hassa_Backend.ActionFilters;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/search")]
[SwaggerGroup("app")]
public sealed class SearchController(ISearchService searchService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(BaseResponse<PagedList<SearchResultDTO>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromQuery] SearchFilterDTO filter,
        CancellationToken cancellationToken)
    {
        var results = await searchService.SearchAsync(filter, cancellationToken);
        var response = BaseResponse<PagedList<SearchResultDTO>>.Success(results);
        return StatusCode(response.StateCode, response);
    }
}
