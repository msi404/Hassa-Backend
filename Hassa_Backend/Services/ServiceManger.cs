using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

internal sealed class ServiceManger(
    IProductService productService,
    IBrandService brandService,
    IPlatformService platformService,
    ICardsRegionService cardsRegionService,
    IPricingService pricingService,
    IPromotionService promotionService,
    IOrderService orderService,
    IOrderItemService orderItemService,
    IPaymentService paymentService,
    IDeliveryService deliveryService,
    IProvinceService provinceService,
    IRegionService regionService,
    IClientAddressService clientAddressService) : IServiceManger
{
    public IProductService ProductService => productService;
    public IBrandService BrandService => brandService;
    public IPlatformService PlatformService => platformService;
    public ICardsRegionService CardsRegionService => cardsRegionService;
    public IPricingService PricingService => pricingService;
    public IPromotionService PromotionService => promotionService;

    public IOrderService OrderService => orderService;
    public IOrderItemService OrderItemService => orderItemService;
    public IPaymentService PaymentService => paymentService;
    public IDeliveryService DeliveryService => deliveryService;

    public IProvinceService ProvinceService => provinceService;
    public IRegionService RegionService => regionService;
    public IClientAddressService ClientAddressService => clientAddressService;
}
