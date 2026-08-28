using Hassa_Backend.Helpers;
using Xunit;

namespace Hassa_Backend.Tests.Security;

public sealed class EnvFileLoaderTests
{
    [Fact]
    public void LoadFirstAvailable_LoadsQuotedValuesAndEscapes()
    {
        var key = $"HASSA_ENV_TEST_{Guid.NewGuid():N}";
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, $"{key}=\"line1\\nline2\\\\value\"{Environment.NewLine}");

            EnvFileLoader.LoadFirstAvailable(path);

            Assert.Equal("line1\nline2\\value", Environment.GetEnvironmentVariable(key));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, null);
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadFirstAvailable_DoesNotOverrideHostEnvironment()
    {
        var key = $"HASSA_ENV_TEST_{Guid.NewGuid():N}";
        var path = Path.GetTempFileName();
        try
        {
            Environment.SetEnvironmentVariable(key, "from-host");
            File.WriteAllText(path, $"{key}=\"from-file\"{Environment.NewLine}");

            EnvFileLoader.LoadFirstAvailable(path);

            Assert.Equal("from-host", Environment.GetEnvironmentVariable(key));
        }
        finally
        {
            Environment.SetEnvironmentVariable(key, null);
            File.Delete(path);
        }
    }
}
