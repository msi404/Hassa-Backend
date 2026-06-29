using FreeMediator;
using Hassa_Backend.DataTransferObjects;

namespace Hassa_Backend.Queries;

public sealed record GetProductsQuery(bool TrackChanges) : IRequest<IEnumerable<ProductDto>>;