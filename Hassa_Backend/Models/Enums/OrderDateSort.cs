namespace Hassa_Backend.Models.Enums;

/// <summary>
/// Explicit date ordering for the order list. When supplied it takes precedence over the
/// generic <c>SortBy</c>/<c>SortDir</c> query parameters.
/// </summary>
public enum OrderDateSort
{
    /// <summary>Most recently created orders first.</summary>
    Newest = 0,

    /// <summary>Oldest orders first.</summary>
    Oldest = 1
}
