using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

public sealed class BadRequestExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not BadRequestException badRequestException)
            return false;

        var response = BaseResponse<object?>.Fail(badRequestException.Message, StatusCodes.Status400BadRequest);

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
