namespace Hassa_Backend.Extensions
{
    public static class SecurityHeadersExtensions
    {
        public static IApplicationBuilder UseContentSecurityPolicy(this IApplicationBuilder app)
        {
            app.Use(async (context, next) =>
            {
                context.Response.Headers.Add("Content-Security-Policy",
                    "default-src 'self'; " +
                    "script-src 'self' 'unsafe-inline'  " +
                    "style-src 'self' 'unsafe-inline'  " +
                    "img-src 'self' data: blob: " +
                    "font-src 'self' " +
                    "connect-src 'self' ws: wss: " +
                    "frame-src 'none'; " +
                    "object-src 'none'; " +
                    "base-uri 'self'; " +
                    "frame-ancestors 'none';");

                await next();
            });

            return app;
        }
    }
}
