namespace Hassa_Backend.DTOs;

using RequestFeatures;

public sealed record PagedResponse<T>(
    IEnumerable<T> Items,
    MetaData MetaData
);