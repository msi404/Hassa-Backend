using FreeMediator;
using Hassa_Backend.DTOs;
using Hassa_Backend.RequestFeatures;

namespace Hassa_Backend.Queries;

public sealed record GetPricesQuery(
    PricingParameters PricingParameters,
    bool TrackChanges
) : IRequest<PagedResponse<PricingDto>>;