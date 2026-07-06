using FreeMediator;
using Hassa_Backend.DTOs;

namespace Hassa_Backend.Queries;

public sealed record GetOrdersQuery(bool TrackChanges) : IRequest<IEnumerable<OrderDto>>;