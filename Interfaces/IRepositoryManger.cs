namespace Hassa_Backend.Interfaces;

public interface IRepositoryManger
{
    IProductRepository Product { get; }
    IOrderRepository Order { get; }
    IPricingRepository Pricing { get; }
}