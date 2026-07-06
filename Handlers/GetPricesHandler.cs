using FreeMapper.Interfaces;
using FreeMediator;
using Hassa_Backend.DTOs;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Queries;

namespace Hassa_Backend.Handlers;

internal sealed class GetPricesHandler(IRepositoryManger repositoryManger, IMapper mapper) : IRequestHandler<GetPricesQuery, PagedResponse<PricingDto>>
{
    public async Task<PagedResponse<PricingDto>> Handle(GetPricesQuery request, CancellationToken cancellationToken)
    {
        var prices = await repositoryManger.Pricing.GetAllPrices(request.PricingParameters, request.TrackChanges);
        var priceDto = mapper.Map<IEnumerable<PricingDto>>(prices)!;
        return new PagedResponse<PricingDto>(
            priceDto,
            prices.MetaData
        );
    }
}