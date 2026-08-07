using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;

namespace Hassa_Backend.Services.Interfaces;

public interface ISearchService
{
    Task<PagedList<SearchResultDTO>> SearchAsync(
        SearchFilterDTO filter,
        CancellationToken cancellationToken = default);
}
