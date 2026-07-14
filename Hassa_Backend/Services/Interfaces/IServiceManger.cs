namespace Hassa_Backend.Services.Interfaces;

public interface IServiceManger
{
    IProductService ProductService { get; }
    IBrandService BrandService { get; }
    IPlatformService PlatformService { get; }
    ICardsRegionService CardsRegionService { get; }
    IPricingService PricingService { get; }
    IPromotionService PromotionService { get; }

    IOrderService OrderService { get; }
    IOrderItemService OrderItemService { get; }
    IPaymentService PaymentService { get; }
    IDeliveryService DeliveryService { get; }

    IProvinceService ProvinceService { get; }
    IRegionService RegionService { get; }
    IClientAddressService ClientAddressService { get; }
}
