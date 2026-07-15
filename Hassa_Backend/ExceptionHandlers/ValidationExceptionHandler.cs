using FluentValidation;
using Hassa_Backend.Models.DTOs.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

public sealed class ValidationExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validationException)
            return false;

        var message = string.Join("; ", validationException.Errors.Select(e => e.ErrorMessage));
        var response = BaseResponse<object>.Fail(message, StatusCodes.Status400BadRequest);

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
