using Hassa_Backend.ActionFilters;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Controllers;

[SwaggerGroup("app", "dashboard")]
public sealed class ClientAddressesController(IServiceManger services)
    : CrudControllerBase<ClientAddressDTO, ClientAddressCreateDTO, ClientAddressUpdateDTO, ClientAddressFilterDTO>(services.ClientAddressService);
