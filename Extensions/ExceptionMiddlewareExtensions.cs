using System.Net;
using Hassa_Backend.Entities.Models;
using Microsoft.AspNetCore.Diagnostics;

namespace Hassa_Backend.Extensions;

public static class ExceptionMiddlewareExtensions
{
    extension(WebApplication app)
    {
        public void ConfigureExceptionHandler()
        {
            app.UseExceptionHandler(appError =>
            {
                app.Run(async context =>
                {
                    context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                    context.Response.ContentType = "application/json";

                    var contextFeature = context.Features.Get<IExceptionHandlerFeature>();
                    if (contextFeature != null)
                    {
                        await context.Response.WriteAsync(new ErrorDetails()
                        {
                            StatusCode = context.Response.StatusCode,
                            Message = "Internal Server Error.",
                        }.ToString());
                    }
                });
            });
        }
    }
}