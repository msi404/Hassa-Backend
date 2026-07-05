using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;

namespace Hassa_Backend.Repositories;

public sealed class RepositoryManger(AppData repositoryContext, IProductRepository productRepository, IOrderRepository orderRepository) : IRepositoryManger
{
    public IProductRepository Product => productRepository;
    public IOrderRepository Order => orderRepository;
    public void Save() => repositoryContext.SaveChanges();
}