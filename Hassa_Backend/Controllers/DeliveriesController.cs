using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;


[SwaggerGroup("dashboard")]
public sealed class DeliveriesController(IServiceManger services)
    : CrudControllerBase<DeliveryDTO, DeliveryCreateDTO, DeliveryUpdateDTO, DeliveryFilterDTO>(
        services.DeliveryService);
