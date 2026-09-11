using Hassa_Backend.Models.DTOs.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.ExceptionHandlers;

/// <summary>
/// Last handler in the chain. Anything the type-specific handlers above did not claim lands here.
/// The real exception message, its type, and its inner-exception chain are logged and, in
/// Development only, echoed in the response for local debugging. Every other environment gets a
/// generic message plus a trace id, since exception text routinely carries DB provider errors,
/// file paths, or upstream endpoint/query details that aren't meant for an external client (M-13).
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
            "Unhandled exception for {Method} {Path} (traceId {TraceId})",
            httpContext.Request.Method,
            httpContext.Request.Path,
            httpContext.TraceIdentifier);

        BaseResponse<object?> response;
        if (environment.IsDevelopment())
        {
            response = BaseResponse<object?>.Fail(exception.Message, StatusCodes.Status500InternalServerError);
            response.Data = new Dictionary<string, object?>
            {
                ["exception"] = exception.GetType().FullName,
                ["inner"] = CollectInnerMessages(exception),
                ["stackTrace"] = exception.StackTrace,
            };
        }
        else
        {
            response = BaseResponse<object?>.Fail(
                "An unexpected error occurred. Please try again later.",
                StatusCodes.Status500InternalServerError);
            response.Data = new Dictionary<string, object?> { ["traceId"] = httpContext.TraceIdentifier };
        }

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
