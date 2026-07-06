using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;

namespace Hassa_Backend.Repositories;

public sealed class RepositoryManger(
    RepositoryContext repositoryContext, 
    IProductRepository productRepository, 
    IOrderRepository orderRepository,
    IPricingRepository pricingRepository
    ) : IRepositoryManger
{
    public IProductRepository Product => productRepository;
    public IOrderRepository Order => orderRepository;
    public IPricingRepository Pricing => pricingRepository;
    public void Save() => repositoryContext.SaveChanges();
}