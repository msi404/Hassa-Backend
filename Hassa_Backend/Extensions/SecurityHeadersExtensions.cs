namespace Hassa_Backend.Extensions
{
    public static class SecurityHeadersExtensions
    {
        // The Scalar API reference UI (/scalar, backed by /openapi/*.json) is served
        // self-hosted (scalar.js / scalar.aspnetcore.js) but bootstraps itself with an
        // inline <script type="module"> and injects inline <style> tags at runtime, so
        // it needs 'unsafe-inline' where the rest of the app (JSON API + SPA fallback)
        // does not.
        private const string DefaultCsp =
            "default-src 'self'; " +
            "script-src 'self'; " +
            "style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data: blob:; " +
            "font-src 'self' data:; " +
            "connect-src 'self'; " +
            "frame-src 'none'; " +
            "object-src 'none'; " +
            "base-uri 'self'; " +
            "form-action 'self'; " +
            "frame-ancestors 'none';";

        private const string ScalarCsp =
            "default-src 'self'; " +
            "script-src 'self' 'unsafe-inline'; " +
            "style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data: blob:; " +
            "font-src 'self' data:; " +
            "connect-src 'self'; " +
            "worker-src 'self' blob:; " +
            "object-src 'none'; " +
            "base-uri 'self'; " +
            "frame-ancestors 'none';";

        public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        {
            app.Use(async (context, next) =>
            {
                var headers = context.Response.Headers;

                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] =
                    "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()";
                headers["Cross-Origin-Opener-Policy"] = "same-origin";
                headers["X-Permitted-Cross-Domain-Policies"] = "none";

                headers["Content-Security-Policy"] = context.Request.Path.StartsWithSegments("/scalar")
                    ? ScalarCsp
                    : DefaultCsp;

                await next();
            });

            return app;
        }
    }
}
