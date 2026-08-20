using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

internal sealed class ServiceManger(
    Lazy<IOrderService> orderService,
    Lazy<IPaymentService> paymentService,
    Lazy<IPaymentTransactionService> paymentTransactionService,
    Lazy<IDeliveryService> deliveryService,
    Lazy<IProvinceService> provinceService,
    Lazy<IRegionService> regionService,
    Lazy<IClientAddressService> clientAddressService,
    Lazy<IBrandService> brandService,
    Lazy<IBannerService> bannerService,
    Lazy<IPlatformService> platformService,
    Lazy<IPlatformTypeService> platformTypeService,
    Lazy<ICardsRegionService> cardsRegionService,
    Lazy<IPromotionService> promotionService,
    Lazy<IProductService> productService) : IServiceManger
{
    public IOrderService OrderService => orderService.Value;
    public IPaymentService PaymentService => paymentService.Value;
    public IPaymentTransactionService PaymentTransactionService => paymentTransactionService.Value;
    public IDeliveryService DeliveryService => deliveryService.Value;

    public IProvinceService ProvinceService => provinceService.Value;
    public IRegionService RegionService => regionService.Value;
    public IClientAddressService ClientAddressService => clientAddressService.Value;

    public IBrandService BrandService => brandService.Value;
    public IBannerService BannerService => bannerService.Value;
    public IPlatformService PlatformService => platformService.Value;
    public IPlatformTypeService PlatformTypeService => platformTypeService.Value;
    public ICardsRegionService CardsRegionService => cardsRegionService.Value;
    public IPromotionService PromotionService => promotionService.Value;
    public IProductService ProductService => productService.Value;
}
