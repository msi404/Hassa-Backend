using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.DTOs.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

public sealed class CardsApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not CardsApiException cardsApiException)
            return false;

        var response = BaseResponse<object?>.Fail(
            cardsApiException.Message,
            StatusCodes.Status502BadGateway);

        httpContext.Response.StatusCode = StatusCodes.Status502BadGateway;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
