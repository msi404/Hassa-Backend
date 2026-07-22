namespace Hassa_Backend.Services.Interfaces;

public interface IServiceManger
{
    IOrderService OrderService { get; }
    IPaymentService PaymentService { get; }
    IPaymentTransactionService PaymentTransactionService { get; }

    IProvinceService ProvinceService { get; }
    IRegionService RegionService { get; }
    IClientAddressService ClientAddressService { get; }
}
