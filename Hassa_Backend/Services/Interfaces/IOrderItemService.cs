using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface IOrderItemService
    : IServiceBase<OrderItemDTO, OrderItemCreateDTO, OrderItemUpdateDTO, OrderItemFilterDTO>
{
}
