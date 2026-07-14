using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;

namespace Hassa_Backend.Repositories;

public sealed class RepositoryManager(
    AppData repositoryContext,
    Lazy<IProductRepository> productRepository,
    Lazy<IBrandRepository> brandRepository,
    Lazy<IPlatformRepository> platformRepository,
    Lazy<ICardsRegionRepository> cardsRegionRepository,
    Lazy<IPricingRepository> pricingRepository,
    Lazy<IPromotionRepository> promotionRepository,
    Lazy<IOrderRepository> orderRepository,
    Lazy<IOrderItemRepository> orderItemRepository,
    Lazy<IPaymentRepository> paymentRepository,
    Lazy<IDeliveryRepository> deliveryRepository,
    Lazy<IProvinceRepository> provinceRepository,
    Lazy<IRegionRepository> regionRepository,
    Lazy<IClientAddressRepository> clientAddressRepository)
    : IRepositoryManger
{
    public IProductRepository Product => productRepository.Value;
    public IBrandRepository Brand => brandRepository.Value;
    public IPlatformRepository Platform => platformRepository.Value;
    public ICardsRegionRepository CardsRegion => cardsRegionRepository.Value;
    public IPricingRepository Pricing => pricingRepository.Value;
    public IPromotionRepository Promotion => promotionRepository.Value;

    public IOrderRepository Order => orderRepository.Value;
    public IOrderItemRepository OrderItem => orderItemRepository.Value;
    public IPaymentRepository Payment => paymentRepository.Value;
    public IDeliveryRepository Delivery => deliveryRepository.Value;

    public IProvinceRepository Province => provinceRepository.Value;
    public IRegionRepository Region => regionRepository.Value;
    public IClientAddressRepository ClientAddress => clientAddressRepository.Value;

    public void Save() => repositoryContext.SaveChanges();
}
