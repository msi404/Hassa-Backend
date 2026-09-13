using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Repositories;

public sealed class BeinConnectSubscriptionRepository(AppData repositoryContext)
    : RepositoryBase<BeinConnectSubscription>(repositoryContext),
        IBeinConnectSubscriptionRepository
{
}
