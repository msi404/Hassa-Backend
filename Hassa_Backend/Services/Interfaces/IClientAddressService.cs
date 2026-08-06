using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Services.Interfaces;

public interface IClientAddressService
    : IServiceBase<ClientAddressDTO, ClientAddressCreateDTO, ClientAddressUpdateDTO, ClientAddressFilterDTO>
{
    Task<IReadOnlyList<ClientAddressDTO>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
