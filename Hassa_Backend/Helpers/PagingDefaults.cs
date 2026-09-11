namespace Hassa_Backend.Helpers;

/// Shared cap for any manually-paginated query (Skip/Take) built from a client-supplied
/// pageSize with no upper-bound validation upstream - without one, a single request can force
/// materialization/serialization of an entire table (M-22, DoS via unbounded paging).
public static class PagingDefaults
{
    public const int MaxPageSize = 200;
}
