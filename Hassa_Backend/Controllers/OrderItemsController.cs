using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
public sealed class OrderItemsController(IServiceManger services)
    : CrudControllerBase<OrderItemDTO, OrderItemCreateDTO, OrderItemUpdateDTO, OrderItemFilterDTO>(services.OrderItemService);
