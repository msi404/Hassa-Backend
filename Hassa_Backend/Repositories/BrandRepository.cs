using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Repositories;

public sealed class BrandRepository(AppData repositoryContext)
    : RepositoryBase<Brand>(repositoryContext), IBrandRepository
{
}
