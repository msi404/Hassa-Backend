using FluentValidation;

namespace Hassa_Backend.Validators;

/// <summary>
/// Image / asset reference fields must hold a <b>site-relative</b> path that the upload
/// pipeline produced ("/uploads/..." or "/images/..."), never an absolute or
/// protocol-relative URL. Accepting an arbitrary URL lets whoever can write the field
/// (a customer for their profile photo, a dashboard user for catalog assets) redirect
/// every viewer's image fetch to a host they control - M-06.
/// <para>
/// TEMPORARY: a bare file name with no slashes (e.g. "abc.webp") is also accepted for now,
/// because the frontend currently sends only the stored file name for some asset fields.
/// Remove this allowance once the frontend sends the full "/uploads/..." path.
/// </para>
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

        // ':' rejects every URI scheme ("http:", "https:", "data:", "javascript:", "file:") and
        // userinfo/port punctuation; the rest block traversal, Windows separators, and
        // control/whitespace smuggling. Applied to bare names and rooted paths alike.
        if (path.Contains("..", StringComparison.Ordinal) ||
            path.Contains('\\') ||
            path.Contains('@') ||
            path.Contains(':') ||
            path.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            return false;

        // TEMPORARY: accept a bare file name (one segment, no separators) because the
        // frontend currently sends only the stored file name for some asset fields.
        if (!path.Contains('/'))
            return true;

        // Must be rooted at the site, and must not be protocol-relative ("//evil.tld/x").
        if (!path.StartsWith('/') || path.StartsWith("//"))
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
            .WithMessage("'{PropertyName}' must be a relative /uploads/... or /images/... path (or a bare file name) from the upload endpoint, not a URL.");

    public static IRuleBuilderOptions<T, TProperty> MustBeSiteRelativeAssetPathList<T, TProperty>(
        this IRuleBuilder<T, TProperty> rule) =>
        rule.Must(value => IsSiteRelativeAssetPathList(value as string))
            .WithMessage("'{PropertyName}' must be a list of relative /uploads/... or /images/... paths (or bare file names), not URLs.");
}
