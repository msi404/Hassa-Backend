using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IProductService : IServiceBase<ProductDTO, ProductCreateDTO, ProductUpdateDTO, ProductFilterDTO>
{
    Task<ProductDTO?> GetById(Guid id, bool? outOfStock);
    Task<ProductDTO?> Patch(Guid id, ProductPatchDTO dto);
}
