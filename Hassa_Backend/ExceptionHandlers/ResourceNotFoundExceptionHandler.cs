using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

public sealed class ResourceNotFoundExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not ResourceNotFoundException notFoundException)
            return false;

        var response = BaseResponse<object?>.Fail(
            notFoundException.Message,
            StatusCodes.Status404NotFound);

        httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
