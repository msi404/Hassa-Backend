using FreeMediator;
using Hassa_Backend.DataTransferObjects;

namespace Hassa_Backend.Queries;

public sealed record GetProductQuery(int Id, bool TrackChanges) : IRequest<ProductDto>;