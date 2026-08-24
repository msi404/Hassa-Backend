


using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs;

namespace Hassa_Backend.Extensions;

public static class DbSetExtensions
{
    public static async Task<PagedList<T>> Paginate<T>(this IQueryable<T> query, BaseFilter filter)
    {
        if (query == null)
            return null;

        query = query.ApplySort(filter.SortBy, filter.SortDir);
        return await PagedList<T>.Create(query, filter.PageNumber, filter.PageSize);
    }
}
