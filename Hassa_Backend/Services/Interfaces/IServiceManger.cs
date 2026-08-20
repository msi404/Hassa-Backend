namespace Hassa_Backend.Services.Interfaces;

public interface IServiceManger
{
    IOrderService OrderService { get; }
    IPaymentService PaymentService { get; }
    IPaymentTransactionService PaymentTransactionService { get; }
    IDeliveryService DeliveryService { get; }

    IProvinceService ProvinceService { get; }
    IRegionService RegionService { get; }
    IClientAddressService ClientAddressService { get; }

    IBrandService BrandService { get; }
    IBannerService BannerService { get; }
    IPlatformService PlatformService { get; }
    IPlatformTypeService PlatformTypeService { get; }
    ICardsRegionService CardsRegionService { get; }
    IPromotionService PromotionService { get; }
    IProductService ProductService { get; }
}
