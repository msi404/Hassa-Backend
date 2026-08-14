using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

public sealed class CartExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not CartException cartException)
            return false;

        var response = BaseResponse<object?>.Fail(cartException.Message, cartException.StatusCode);
        httpContext.Response.StatusCode = cartException.StatusCode;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
