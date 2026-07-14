using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;

namespace Hassa_Backend.Repositories;

public sealed class RepositoryManager(
    AppData repositoryContext,
    Lazy<IProductRepository> productRepository,
    Lazy<IOrderRepository> orderRepository)
    : IRepositoryManger
{
    public IProductRepository Product => productRepository.Value;

    public IOrderRepository Order => orderRepository.Value;

    public void Save() => repositoryContext.SaveChanges();
}