namespace Hassa_Backend.Helpers;

/// <summary>
/// Loads local development secrets from the first existing .env file. Variables already
/// supplied by the host/deployment environment always take precedence.
/// </summary>
public static class EnvFileLoader
{
    public static void LoadFirstAvailable(params string[] candidatePaths)
    {
        var path = candidatePaths.FirstOrDefault(File.Exists);
        if (path is null)
            return;

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            if (line.StartsWith("export ", StringComparison.Ordinal))
                line = line[7..].TrimStart();

            var separator = line.IndexOf('=');
            if (separator <= 0)
                continue;

            var key = line[..separator].Trim();
            if (!IsValidKey(key) || Environment.GetEnvironmentVariable(key) is not null)
                continue;

            var value = ParseValue(line[(separator + 1)..].Trim());
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    private static string ParseValue(string value)
    {
        if (value.Length < 2)
            return value;

        if (value[0] == '\'' && value[^1] == '\'')
            return value[1..^1];

        if (value[0] != '"' || value[^1] != '"')
            return value;

        var content = value.AsSpan(1, value.Length - 2);
        var result = new System.Text.StringBuilder(content.Length);
        for (var index = 0; index < content.Length; index++)
        {
            if (content[index] != '\\' || index + 1 >= content.Length)
            {
                result.Append(content[index]);
                continue;
            }

            var escaped = content[++index];
            if (escaped is not ('n' or 'r' or '"' or '\\'))
            {
                result.Append('\\');
                result.Append(escaped);
                continue;
            }

            result.Append(escaped switch
            {
                'n' => '\n',
                'r' => '\r',
                _ => escaped
            });
        }

        return result.ToString();
    }

    private static bool IsValidKey(string key)
        => key.Length > 0 && key.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '_' or ':' or '.');
}
