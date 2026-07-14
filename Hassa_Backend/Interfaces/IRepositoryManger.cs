namespace Hassa_Backend.Interfaces;

public interface IRepositoryManger
{
    IProductRepository Product { get; }
    IBrandRepository Brand { get; }
    IPlatformRepository Platform { get; }
    ICardsRegionRepository CardsRegion { get; }
    IPricingRepository Pricing { get; }
    IPromotionRepository Promotion { get; }

    IOrderRepository Order { get; }
    IOrderItemRepository OrderItem { get; }
    IPaymentRepository Payment { get; }
    IDeliveryRepository Delivery { get; }

    IProvinceRepository Province { get; }
    IRegionRepository Region { get; }
    IClientAddressRepository ClientAddress { get; }

    void Save();
}
