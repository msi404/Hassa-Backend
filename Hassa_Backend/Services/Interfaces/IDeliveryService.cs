using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface IDeliveryService
    : IServiceBase<DeliveryDTO, DeliveryCreateDTO, DeliveryUpdateDTO, DeliveryFilterDTO>
{
}
