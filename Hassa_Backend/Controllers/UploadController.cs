using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[SwaggerGroup("dashboard")]
[Authorize]
[ServiceFilter(typeof(DynamicAuthActionFilter))]
public sealed class UploadController(IFileStorageService storage) : ControllerBase
{
    [HttpGet]
    public IActionResult GetAll([FromQuery] string? folder = null)
    {
        try
        {
            var urls = storage.GetAll(folder);
            var response = BaseResponse<IReadOnlyList<string>>.Success(urls);
            return StatusCode(response.StateCode, response);
        }
        catch (ArgumentException ex)
        {
            var response = BaseResponse<IReadOnlyList<string>>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] string folder = "products", CancellationToken ct = default)
    {
        try
        {
            var url = await storage.SaveAsync(file, folder, ct);
            var response = BaseResponse<string>.Success(url, "Uploaded successfully.", StatusCodes.Status201Created);
            return StatusCode(response.StateCode, response);
        }
        catch (ArgumentException ex)
        {
            var response = BaseResponse<string>.Fail(ex.Message, StatusCodes.Status400BadRequest);
            return StatusCode(response.StateCode, response);
        }
    }

    [HttpDelete]
    public IActionResult Delete([FromQuery] string path)
    {
        var deleted = storage.Delete(path);
        var response = deleted
            ? BaseResponse<bool>.Success(true, "Deleted successfully.")
            : BaseResponse<bool>.Fail("File not found.", StatusCodes.Status404NotFound);
        return StatusCode(response.StateCode, response);
    }
}
