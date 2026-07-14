using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.UserManagment;

namespace Hassa_Backend.Repositories;

public sealed class ProvinceRepository(AppData repositoryContext)
    : RepositoryBase<Province>(repositoryContext), IProvinceRepository
{
}
