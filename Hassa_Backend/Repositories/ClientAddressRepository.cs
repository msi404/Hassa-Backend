using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.UserManagment;

namespace Hassa_Backend.Repositories;

public sealed class ClientAddressRepository(AppData repositoryContext)
    : RepositoryBase<ClientAddress>(repositoryContext), IClientAddressRepository
{
}
