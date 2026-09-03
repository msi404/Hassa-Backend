using FluentValidation;

namespace Hassa_Backend.Validators;

/// <summary>
/// Image / asset reference fields must hold a <b>site-relative</b> path that the upload
/// pipeline produced ("/uploads/..." or "/images/..."), never an absolute or
/// protocol-relative URL. Accepting an arbitrary URL lets whoever can write the field
/// (a customer for their profile photo, a dashboard user for catalog assets) redirect
/// every viewer's image fetch to a host they control - M-06.
/// </summary>
public static class AssetPathRules
{
    private static readonly string[] AllowedPrefixes = { "/uploads/", "/images/" };
    private static readonly char[] ListSeparators = { ',', ';', '\n', '\r' };

    public static bool IsSiteRelativeAssetPath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var path = value.Trim();

        // Must be rooted at the site, and must not be protocol-relative ("//evil.tld/x").
        if (!path.StartsWith('/') || path.StartsWith("//"))
            return false;

        // ':' rejects every URI scheme ("http:", "https:", "data:", "javascript:", "file:") and
        // userinfo/port punctuation; the rest block traversal, Windows separators, and
        // control/whitespace smuggling.
        if (path.Contains("..", StringComparison.Ordinal) ||
            path.Contains('\\') ||
            path.Contains('@') ||
            path.Contains(':') ||
            path.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            return false;

        return AllowedPrefixes.Any(prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>A separator-delimited ("," ";" or newline) list where every entry is a site-relative asset path.</summary>
    public static bool IsSiteRelativeAssetPathList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var parts = value.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length > 0 && Array.TrueForAll(parts, IsSiteRelativeAssetPath);
    }

    public static IRuleBuilderOptions<T, TProperty> MustBeSiteRelativeAssetPath<T, TProperty>(
        this IRuleBuilder<T, TProperty> rule) =>
        rule.Must(value => IsSiteRelativeAssetPath(value as string))
            .WithMessage("'{PropertyName}' must be a relative /uploads/... or /images/... path from the upload endpoint, not a URL.");

    public static IRuleBuilderOptions<T, TProperty> MustBeSiteRelativeAssetPathList<T, TProperty>(
        this IRuleBuilder<T, TProperty> rule) =>
        rule.Must(value => IsSiteRelativeAssetPathList(value as string))
            .WithMessage("'{PropertyName}' must be a list of relative /uploads/... or /images/... paths, not URLs.");
}
