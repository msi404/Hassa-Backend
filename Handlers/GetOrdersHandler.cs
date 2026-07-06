using FreeMapper.Interfaces;
using FreeMediator;
using Hassa_Backend.DTOs;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Queries;

namespace Hassa_Backend.Handlers;

internal sealed class GetOrdersHandler(IRepositoryManger repositoryManger, IMapper mapper) : IRequestHandler<GetOrdersQuery, IEnumerable<OrderDto>>
{
    public async Task<IEnumerable<OrderDto>> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
    {
        var orders = await repositoryManger.Order.GetAllOrders(request.TrackChanges);
        var orderDto = mapper.Map<IEnumerable<OrderDto>>(orders)!;
        return orderDto;    
    }
}