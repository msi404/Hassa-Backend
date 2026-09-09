using Asp.Versioning;
using Asp.Versioning.Conventions;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Hassa_Backend.Extensions;

/// <summary>
/// API versioning wiring. The scheme is URL-segment based (<c>/api/v1/orders</c>); an unspecified
/// version resolves to <see cref="DefaultApiVersion"/> so callers that still hit the pre-versioning
/// URLs keep working (see <see cref="LegacyApiVersionRewriteMiddleware"/>).
/// </summary>
public static class ApiVersioningExtensions
{
    public static readonly ApiVersion DefaultApiVersion = new(1, 0);

    /// <summary>The version token spliced into every controller route by <see cref="VersionedRouteConvention"/>.</summary>
    public const string VersionRouteToken = "v{version:apiVersion}";

    public static IServiceCollection AddApiVersioningConfig(this IServiceCollection services)
    {
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = DefaultApiVersion;
                // Pre-versioning URLs (and the legacy-path rewrite) carry no version - treat them as v1.
                options.AssumeDefaultVersionWhenUnspecified = true;
                // Emit api-supported-versions / api-deprecated-versions response headers.
                options.ReportApiVersions = true;
                options.ApiVersionReader = ApiVersionReader.Combine(
                    new UrlSegmentApiVersionReader(),
                    new HeaderApiVersionReader("X-Api-Version"),
                    new QueryStringApiVersionReader("api-version"));
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                // Replace {version:apiVersion} with the concrete version in the generated OpenAPI paths.
                // GroupNameFormat is intentionally left unset: the OpenAPI documents here are split by
                // audience ("app" / "dashboard"), not by version, and assigning a version group name
                // would empty those documents. Revisit when a second version ships.
                options.SubstituteApiVersionInUrl = true;
            });

        return services;
    }
}

/// <summary>
/// Rewrites every attribute-routed controller from <c>api/{rest}</c> to
/// <c>api/v{version:apiVersion}/{rest}</c> in one place, so individual controllers need no
/// <c>[Route]</c> or <c>[ApiVersion]</c> changes. Controllers marked <see cref="ApiVersionNeutralAttribute"/>
/// or already carrying the version token are left untouched.
/// </summary>
public sealed class VersionedRouteConvention : IControllerModelConvention
{
    private const string ApiPrefix = "api/";

    public void Apply(ControllerModel controller)
    {
        var isVersionNeutral = controller.Attributes.OfType<ApiVersionNeutralAttribute>().Any();
        if (isVersionNeutral)
            return;

        foreach (var selector in controller.Selectors)
        {
            var template = selector.AttributeRouteModel?.Template;
            if (string.IsNullOrEmpty(template))
                continue;
            if (!template.StartsWith(ApiPrefix, StringComparison.OrdinalIgnoreCase))
                continue;
            if (template.Contains("{version:apiVersion}", StringComparison.OrdinalIgnoreCase))
                continue;

            selector.AttributeRouteModel!.Template =
                $"{ApiPrefix}{ApiVersioningExtensions.VersionRouteToken}/{template[ApiPrefix.Length..]}";
        }
    }
}

/// <summary>
/// Transitional shim: a request to a pre-versioning path such as <c>/api/orders</c> (or an external
/// payment webhook posted to its old URL) is internally rewritten to <c>/api/v1/orders</c> so it
/// still routes. Remove once every client and webhook registration uses an explicit <c>/api/v{n}/</c>
/// path. Requests that already carry a version segment, and the OpenAPI/Scalar endpoints, are left alone.
/// </summary>
public sealed class LegacyApiVersionRewriteMiddleware(RequestDelegate next)
{
    private static readonly PathString ApiBase = new("/api");

    public Task Invoke(HttpContext context)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments(ApiBase, StringComparison.OrdinalIgnoreCase, out var remaining)
            && remaining.HasValue)
        {
            var rest = remaining.Value!.TrimStart('/');
            var firstSegment = rest.Length == 0
                ? string.Empty
                : rest.Split('/', 2)[0];

            if (!LooksLikeVersionSegment(firstSegment))
            {
                context.Request.Path = $"/api/v{ApiVersioningExtensions.DefaultApiVersion.MajorVersion}/{rest}";
            }
        }

        return next(context);
    }

    private static bool LooksLikeVersionSegment(string segment)
    {
        if (segment.Length < 2 || (segment[0] != 'v' && segment[0] != 'V'))
            return false;

        for (var i = 1; i < segment.Length; i++)
        {
            if (!char.IsDigit(segment[i]))
                return false;
        }

        return true;
    }
}

public static class LegacyApiVersionRewriteExtensions
{
    public static IApplicationBuilder UseLegacyApiVersionRewrite(this IApplicationBuilder app)
        => app.UseMiddleware<LegacyApiVersionRewriteMiddleware>();
}
