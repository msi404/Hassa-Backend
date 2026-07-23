using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

internal sealed class ServiceManger(
    Lazy<IOrderService> orderService,
    Lazy<IPaymentService> paymentService,
    Lazy<IPaymentTransactionService> paymentTransactionService,
    Lazy<IProvinceService> provinceService,
    Lazy<IRegionService> regionService,
    Lazy<IClientAddressService> clientAddressService) : IServiceManger
{
    public IOrderService OrderService => orderService.Value;
    public IPaymentService PaymentService => paymentService.Value;
    public IPaymentTransactionService PaymentTransactionService => paymentTransactionService.Value;

    public IProvinceService ProvinceService => provinceService.Value;
    public IRegionService RegionService => regionService.Value;
    public IClientAddressService ClientAddressService => clientAddressService.Value;
}
