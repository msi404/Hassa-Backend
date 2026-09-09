using System.Reflection;
using Asp.Versioning;
using Hassa_Backend.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Xunit;

namespace Hassa_Backend.Tests.Extensions;

public sealed class VersionedRouteConventionTests
{
    [Theory]
    [InlineData("api/[controller]", "api/v{version:apiVersion}/[controller]")]
    [InlineData("api/bein", "api/v{version:apiVersion}/bein")]
    [InlineData("api/payments", "api/v{version:apiVersion}/payments")]
    public void Splices_the_version_segment_after_the_api_prefix(string template, string expected)
    {
        var controller = ControllerWith(template);

        new VersionedRouteConvention().Apply(controller);

        Assert.Equal(expected, controller.Selectors[0].AttributeRouteModel!.Template);
    }

    [Fact]
    public void Is_idempotent_when_the_template_already_carries_a_version()
    {
        var controller = ControllerWith("api/v{version:apiVersion}/orders");

        new VersionedRouteConvention().Apply(controller);

        Assert.Equal("api/v{version:apiVersion}/orders", controller.Selectors[0].AttributeRouteModel!.Template);
    }

    [Fact]
    public void Leaves_version_neutral_controllers_untouched()
    {
        var controller = ControllerWith("api/health", new ApiVersionNeutralAttribute());

        new VersionedRouteConvention().Apply(controller);

        Assert.Equal("api/health", controller.Selectors[0].AttributeRouteModel!.Template);
    }

    [Fact]
    public void Ignores_routes_that_do_not_start_with_the_api_prefix()
    {
        var controller = ControllerWith("internal/metrics");

        new VersionedRouteConvention().Apply(controller);

        Assert.Equal("internal/metrics", controller.Selectors[0].AttributeRouteModel!.Template);
    }

    private static ControllerModel ControllerWith(string template, params object[] attributes)
    {
        var controller = new ControllerModel(typeof(SampleController).GetTypeInfo(), attributes)
        {
            Selectors =
            {
                new SelectorModel
                {
                    AttributeRouteModel = new AttributeRouteModel { Template = template }
                }
            }
        };
        return controller;
    }

    private sealed class SampleController;
}

public sealed class LegacyApiVersionRewriteMiddlewareTests
{
    [Theory]
    [InlineData("/api/orders", "/api/v1/orders")]
    [InlineData("/api/orders/42", "/api/v1/orders/42")]
    [InlineData("/api/bein/callback", "/api/v1/bein/callback")]
    [InlineData("/API/Orders", "/api/v1/Orders")]
    public async Task Rewrites_unversioned_api_paths_to_the_default_version(string incoming, string expected)
    {
        var seen = await RunAsync(incoming);
        Assert.Equal(expected, seen);
    }

    [Theory]
    [InlineData("/api/v1/orders")]
    [InlineData("/api/v2/orders")]
    [InlineData("/openapi/app.json")]
    [InlineData("/scalar/index.html")]
    [InlineData("/index.html")]
    public async Task Leaves_versioned_and_non_api_paths_alone(string incoming)
    {
        var seen = await RunAsync(incoming);
        Assert.Equal(incoming, seen);
    }

    private static async Task<string> RunAsync(string incomingPath)
    {
        string? observed = null;
        var middleware = new LegacyApiVersionRewriteMiddleware(ctx =>
        {
            observed = ctx.Request.Path.Value;
            return Task.CompletedTask;
        });

        var context = new DefaultHttpContext();
        context.Request.Path = incomingPath;
        await middleware.Invoke(context);

        return observed!;
    }
}
