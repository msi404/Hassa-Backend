using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Services.Interfaces;

public interface IProductService
    : IServiceBase<ProductDTO, ProductCreateDTO, ProductUpdateDTO, ProductFilterDTO>
{
}
