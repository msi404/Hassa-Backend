using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface IOrderService
    : IServiceBase<OrderDTO, OrderCreateDTO, OrderUpdateDTO, OrderFilterDTO>
{
}
