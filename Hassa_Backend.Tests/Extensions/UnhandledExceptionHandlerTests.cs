using System.Text.Json;
using Hassa_Backend.ExceptionHandlers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hassa_Backend.Tests.Extensions;

public sealed class UnhandledExceptionHandlerTests
{
    [Fact]
    public async Task Returns_the_real_message_and_a_structured_500_body()
    {
        var (handled, body) = await RunAsync(
            new InvalidOperationException("Boxy rejected the dispatch", new TimeoutException("upstream timed out")),
            environmentName: Environments.Production);

        Assert.True(handled);
        Assert.Equal(500, body.GetProperty("stateCode").GetInt32());
        Assert.False(body.GetProperty("isSuccess").GetBoolean());
        Assert.Equal("Boxy rejected the dispatch", body.GetProperty("message").GetString());

        var data = body.GetProperty("data");
        Assert.Equal("System.InvalidOperationException", data.GetProperty("exception").GetString());
        Assert.Equal("TimeoutException: upstream timed out", data.GetProperty("inner")[0].GetString());
        Assert.False(data.TryGetProperty("stackTrace", out _));
    }

    [Fact]
    public async Task Includes_the_stack_trace_only_in_development()
    {
        var (_, body) = await RunAsync(new Exception("kaboom"), environmentName: Environments.Development);
        Assert.True(body.GetProperty("data").TryGetProperty("stackTrace", out _));
    }

    private static async Task<(bool Handled, JsonElement Body)> RunAsync(Exception exception, string environmentName)
    {
        var handler = new UnhandledExceptionHandler(
            NullLogger<UnhandledExceptionHandler>.Instance,
            new StubEnvironment { EnvironmentName = environmentName });

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/v1/orders";
        var stream = new MemoryStream();
        context.Response.Body = stream;

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        stream.Position = 0;
        var body = JsonDocument.Parse(stream.ToArray()).RootElement.Clone();
        Assert.Equal(500, context.Response.StatusCode);
        return (handled, body);
    }

    private sealed class StubEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
