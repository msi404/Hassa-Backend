using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;

namespace Hassa_Backend.Repositories;

public sealed class DeliveryRepository(AppData repositoryContext)
    : RepositoryBase<Delivery>(repositoryContext), IDeliveryRepository
{
}
