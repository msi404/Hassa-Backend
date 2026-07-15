using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

internal sealed class ServiceManger(
    Lazy<IProductService> productService,
    Lazy<IBrandService> brandService,
    Lazy<IPlatformService> platformService,
    Lazy<ICardsRegionService> cardsRegionService,
    Lazy<IPricingService> pricingService,
    Lazy<IPromotionService> promotionService,
    Lazy<IOrderService> orderService,
    Lazy<IOrderItemService> orderItemService,
    Lazy<IPaymentService> paymentService,
    Lazy<IDeliveryService> deliveryService,
    Lazy<IProvinceService> provinceService,
    Lazy<IRegionService> regionService,
    Lazy<IClientAddressService> clientAddressService) : IServiceManger
{
    public IProductService ProductService => productService.Value;
    public IBrandService BrandService => brandService.Value;
    public IPlatformService PlatformService => platformService.Value;
    public ICardsRegionService CardsRegionService => cardsRegionService.Value;
    public IPricingService PricingService => pricingService.Value;
    public IPromotionService PromotionService => promotionService.Value;

    public IOrderService OrderService => orderService.Value;
    public IOrderItemService OrderItemService => orderItemService.Value;
    public IPaymentService PaymentService => paymentService.Value;
    public IDeliveryService DeliveryService => deliveryService.Value;

    public IProvinceService ProvinceService => provinceService.Value;
    public IRegionService RegionService => regionService.Value;
    public IClientAddressService ClientAddressService => clientAddressService.Value;
}
