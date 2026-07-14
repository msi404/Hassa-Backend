using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

internal sealed class ServiceManger(IOrderService orderService) : IServiceManger
{
    public IOrderService OrderService => orderService;
}