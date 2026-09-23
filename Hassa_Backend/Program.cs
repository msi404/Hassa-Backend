using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;
using System.Text.Json.Serialization;
using Hassa_Backend.Models.Entities.UserManagment;

EnvFileLoader.LoadFirstAvailable(
    Path.Combine(Directory.GetCurrentDirectory(), ".env"),
    Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", ".env")));

var builder = WebApplication.CreateBuilder(args);

ConfigProvider.config = builder.Configuration;

builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles)
    .AddMvcOptions(options => options.Conventions.Add(new VersionedRouteConvention()));
builder.Services.AddApiVersioningConfig();
builder.Services.AddSizeLimit();
builder.Services.AddDbConnection();
AppServicesExtensions.AddCors(builder.Services);
builder.Services.AddIdentityConfig();
builder.Services.AddAuthConfig();
builder.Services.CentralizeAPiRespose();
builder.Services.AddServices(builder.Environment);
// 1. Configure Forwarded Headers
// The app runs behind a TLS-terminating reverse proxy that forwards cleartext HTTP
// with X-Forwarded-Proto: https. Without honoring that header, Request.IsHttps stays
// false for every request, which silently disables UseHsts() (the Strict-Transport-Security
// header is never emitted) and UseHttpsRedirection() (no redirect is issued).
// X-Forwarded-Proto is trusted from any direct peer. Kestrel is never directly internet-reachable
// in this deployment (TLS always terminates at a proxy in front of it), and the only consequence
// of a spoofed scheme here is the UseHsts()/UseHttpsRedirection() decision below - not
// authentication, authorization, or rate limiting. This is intentionally separate from the
// X-Forwarded-For trust boundary below: a production outage showed the real reverse proxy is not
// always on loopback, and X-Forwarded-For needs the narrower, correctly-scoped trust (M-32) while
// X-Forwarded-Proto does not.
var forwardedProtoOptions = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedProto };
forwardedProtoOptions.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Any, 0));
forwardedProtoOptions.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.IPv6Any, 0));

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;

    // M-32: KnownProxies/KnownNetworks default to loopback-only (ASP.NET Core's built-in default),
    // so ForwardedHeadersMiddleware only honors X-Forwarded-For when it arrives from a
    // directly-connecting proxy on this same host. Previously this block cleared both lists to
    // "trust everyone", which let ANY caller set X-Forwarded-For directly and have it accepted
    // verbatim as Connection.RemoteIpAddress - defeating the IP-keyed "authentication" rate limiter
    // (AppServiceExtentions.cs) via trivial header rotation, and poisoning IP-based logging/audit
    // trails the same way. If the real reverse proxy is NOT on this host (e.g. an external load
    // balancer), add its address/CIDR via ForwardedHeaders:TrustedProxies /
    // ForwardedHeaders:TrustedNetworks below instead of clearing the lists - do not restore the
    // .Clear() calls, and do not widen this to match the Proto trust above: unlike scheme, a
    // spoofed IP directly defeats the rate limiter.
    foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:TrustedProxies").Get<string[]>() ?? [])
    {
        if (IPAddress.TryParse(proxy, out var address))
            options.KnownProxies.Add(address);
    }

    foreach (var network in builder.Configuration.GetSection("ForwardedHeaders:TrustedNetworks").Get<string[]>() ?? [])
    {
        var parts = network.Split('/', 2);
        if (parts.Length == 2 && IPAddress.TryParse(parts[0], out var prefix) && int.TryParse(parts[1], out var prefixLength))
            options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(prefix, prefixLength));
    }
});

//builder.Services.AddScalarOpenApiConfig();
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});
// Kestrel listens on HTTP only (TLS terminates at the proxy), so UseHttpsRedirection
// cannot infer a target port. Pin it to the public HTTPS port explicitly.
builder.Services.AddHttpsRedirection(options => options.HttpsPort = 443);
var app = builder.Build();

CurrentUser.Configure(app.Services.GetRequiredService<IHttpContextAccessor>());

app.UseForwardedHeaders(forwardedProtoOptions);
app.UseForwardedHeaders();
app.UseExceptionHandler();

app.UseHsts();
app.UseHttpsRedirection();
app.UseSecurityHeaders();
app.UseStaticFiles();
// Transitional: map pre-versioning /api/* URLs onto /api/v1/*. Must run before routing.
app.UseLegacyApiVersionRewrite();
app.UseRouting();
app.UseCors("AllowAll");


//await app.UseIdentitySeedRoles(Roles.SuperAdmin, Roles.Admin, Roles.User, Roles.Customer);
app.UseAuth();

// After UseAuth so context.User is populated - the middleware only logs authenticated requests.
app.UseUserActivityLogging();
//await app.UseSeeder();
//await app.UseDomainSeeder();
//await app.UseSeedRolePermissions(Roles.SuperAdmin);

//app.UseCustomScalar();

app.MapControllers();
app.MapSSE();

app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();
