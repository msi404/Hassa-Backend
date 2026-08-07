using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class SearchService(AppData data) : ISearchService
{
    public async Task<PagedList<SearchResultDTO>> SearchAsync(
        SearchFilterDTO filter,
        CancellationToken cancellationToken = default)
    {
        var term = filter.Query.Trim();
        var escapedTerm = EscapeLikePattern(term);
        var exactPattern = escapedTerm;
        var startsWithPattern = $"{escapedTerm}%";
        var containsPattern = $"%{escapedTerm}%";
        var isGuid = Guid.TryParse(term, out var guid);
        var isInteger = int.TryParse(term, out var integer);
        var now = DateTime.UtcNow;

        // Keep global app search limited to entities exposed by the mobile app.
        // Dashboard and customer-private entities must never be added here.
        var queries = new List<IQueryable<SearchResultDTO>>
        {
            data.Brands.AsNoTracking()
                .Where(x =>
                    (isGuid && x.Id == guid) ||
                    EF.Functions.ILike(x.Title, containsPattern, "\\") ||
                    EF.Functions.ILike(x.TitleEn, containsPattern, "\\"))
                .Select(x => new SearchResultDTO
                {
                    EntityType = "Brand",
                    Id = x.Id,
                    Title = x.Title,
                    Subtitle = x.TitleEn,
                    ImagePath = x.ImagePath,
                    CreatedAt = x.CreatedAt,
                    Score = isGuid && x.Id == guid ? 100
                        : EF.Functions.ILike(x.Title, exactPattern, "\\") || EF.Functions.ILike(x.TitleEn, exactPattern, "\\") ? 90
                        : EF.Functions.ILike(x.Title, startsWithPattern, "\\") || EF.Functions.ILike(x.TitleEn, startsWithPattern, "\\") ? 60 : 20
                }),

            data.Offers.AsNoTracking()
                .Where(x => x.IsActive && now >= x.StartDate && now <= x.EndDate &&
                    x.Items.Any(item => item.Product.IsPublished) &&
                    ((isGuid && x.Id == guid) ||
                     EF.Functions.ILike(x.Title, containsPattern, "\\") ||
                     (x.Description != null && EF.Functions.ILike(x.Description, containsPattern, "\\"))))
                .Select(x => new SearchResultDTO
                {
                    EntityType = "Offer",
                    Id = x.Id,
                    Title = x.Title,
                    Subtitle = x.Description,
                    ImagePath = x.ImagePath,
                    CreatedAt = x.CreatedAt,
                    Score = isGuid && x.Id == guid ? 100
                        : EF.Functions.ILike(x.Title, exactPattern, "\\") ? 90
                        : EF.Functions.ILike(x.Title, startsWithPattern, "\\") ? 60 : 20
                }),

            data.Platforms.AsNoTracking()
                .Where(x =>
                    (isGuid && (x.Id == guid || x.PlatformParantId == guid)) ||
                    EF.Functions.ILike(x.Name, containsPattern, "\\") ||
                    EF.Functions.ILike(x.NameEn, containsPattern, "\\") ||
                    (x.PlatformApiId != null && EF.Functions.ILike(x.PlatformApiId, containsPattern, "\\")))
                .Select(x => new SearchResultDTO
                {
                    EntityType = "Platform",
                    Id = x.Id,
                    Title = x.Name,
                    Subtitle = x.NameEn,
                    ImagePath = x.ImagePath,
                    CreatedAt = x.CreatedAt,
                    Score = isGuid && x.Id == guid ? 100
                        : EF.Functions.ILike(x.Name, exactPattern, "\\") || EF.Functions.ILike(x.NameEn, exactPattern, "\\") ? 90
                        : EF.Functions.ILike(x.Name, startsWithPattern, "\\") || EF.Functions.ILike(x.NameEn, startsWithPattern, "\\") ? 60 : 20
                }),

            data.Products.AsNoTracking()
                .Where(x => x.IsPublished &&
                    ((isGuid && (x.Id == guid || x.BrandId == guid || x.PlatformId == guid)) ||
                     EF.Functions.ILike(x.Title, containsPattern, "\\") ||
                     EF.Functions.ILike(x.TitleEn, containsPattern, "\\") ||
                     EF.Functions.ILike(x.Description, containsPattern, "\\") ||
                     EF.Functions.ILike(x.DescriptionEn, containsPattern, "\\") ||
                     EF.Functions.ILike(x.Instructions, containsPattern, "\\") ||
                     EF.Functions.ILike(x.InstructionsEn, containsPattern, "\\") ||
                     (isInteger && x.ApiProductId == integer)))
                .Select(x => new SearchResultDTO
                {
                    EntityType = "Product",
                    Id = x.Id,
                    Title = x.Title,
                    Subtitle = x.TitleEn,
                    ImagePath = x.ImagePath,
                    CreatedAt = x.CreatedAt,
                    Score = isGuid && x.Id == guid ? 100
                        : EF.Functions.ILike(x.Title, exactPattern, "\\") || EF.Functions.ILike(x.TitleEn, exactPattern, "\\") ? 90
                        : EF.Functions.ILike(x.Title, startsWithPattern, "\\") || EF.Functions.ILike(x.TitleEn, startsWithPattern, "\\") ? 60 : 20
                })
        };

        var pageNumber = Math.Max(1, filter.PageNumber);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);

        var countQuery = queries
            .Select(query => query.Select(result => result.Id))
            .Aggregate((current, next) => current.Concat(next));
        var totalCount = await countQuery.CountAsync(cancellationToken);

        var offset = (long)(pageNumber - 1) * pageSize;
        if (offset >= totalCount)
            return new PagedList<SearchResultDTO>([], pageNumber, pageSize, totalCount);

        var takePerEntity = (int)Math.Min(offset + pageSize, int.MaxValue);
        var candidateCapacity = (int)Math.Min(totalCount, (long)takePerEntity * queries.Count);
        var candidates = new List<SearchResultDTO>(candidateCapacity);
        foreach (var entityQuery in queries)
        {
            var entityResults = await entityQuery
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Title)
                .Take(takePerEntity)
                .ToListAsync(cancellationToken);
            candidates.AddRange(entityResults);
        }

        var items = candidates
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.EntityType, StringComparer.Ordinal)
            .ThenBy(x => x.Title, StringComparer.Ordinal)
            .Skip((int)offset)
            .Take(pageSize)
            .ToList();

        return new PagedList<SearchResultDTO>(items, pageNumber, pageSize, totalCount);
    }

    private static string EscapeLikePattern(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
