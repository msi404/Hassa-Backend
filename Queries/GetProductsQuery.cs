using FreeMediator;
using Hassa_Backend.DTOs;

namespace Hassa_Backend.Queries;

public sealed record GetProductsQuery(bool TrackChanges) : IRequest<IEnumerable<ProductDto>>;