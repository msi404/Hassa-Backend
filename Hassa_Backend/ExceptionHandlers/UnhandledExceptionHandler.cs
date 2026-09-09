using Hassa_Backend.Models.DTOs.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

/// <summary>
/// Last handler in the chain. Anything the type-specific handlers above did not claim lands here and
/// is returned as a structured <see cref="BaseResponse{T}"/> carrying the real exception message and
/// its inner-exception chain, instead of an empty HTTP 500. Purely response shaping - it changes no
/// application behaviour and swallows nothing that a more specific handler would have taken.
/// </summary>
public sealed class UnhandledExceptionHandler(
    ILogger<UnhandledExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Keep the same diagnostics the bare UseExceptionHandler() pipeline would have logged.
        logger.LogError(
            exception,
            "Unhandled exception for {Method} {Path}",
            httpContext.Request.Method,
            httpContext.Request.Path);

        var details = new Dictionary<string, object?>
        {
            ["exception"] = exception.GetType().FullName,
            ["inner"] = CollectInnerMessages(exception),
        };

        if (environment.IsDevelopment())
            details["stackTrace"] = exception.StackTrace;

        var response = BaseResponse<object?>.Fail(exception.Message, StatusCodes.Status500InternalServerError);
        response.Data = details;

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }

    private static IReadOnlyList<string> CollectInnerMessages(Exception exception)
    {
        var messages = new List<string>();
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
            messages.Add($"{inner.GetType().Name}: {inner.Message}");
        return messages;
    }
}
