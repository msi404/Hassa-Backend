using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.LikeCard;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

public sealed class LikeCardApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not LikeCardApiException likeCardApiException)
            return false;

        var response = BaseResponse<object?>.Fail(
            likeCardApiException.Message,
            StatusCodes.Status502BadGateway);

        httpContext.Response.StatusCode = StatusCodes.Status502BadGateway;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
