using FreeMapper.Interfaces;
using FreeMediator;
using Hassa_Backend.DataTransferObjects;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Queries;

namespace Hassa_Backend.Handlers;

internal sealed class GetProductsHandler(IRepositoryManger repositoryManger, IMapper mapper) : IRequestHandler<GetProductsQuery, IEnumerable<ProductDto>>
{
    public async Task<IEnumerable<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        var products = await repositoryManger.Product.GetAllProducts(request.TrackChanges);
        var productsDto = mapper.Map<IEnumerable<ProductDto>>(products)!;
        return productsDto;
    }
}   