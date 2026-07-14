using Hassa_Backend.Helpers;

namespace Hassa_Backend.Services.Interfaces;

public interface IServiceBase<TDto, TCreateDto, TUpdateDto, TFilterDto>
{
    Task<PagedList<object>> GetAll(TFilterDto filter);
    Task<TDto?> GetById(Guid id);
    Task<TDto> Create(TCreateDto dto);
    Task<TDto?> Update(Guid id, TUpdateDto dto);
    Task<bool> Delete(Guid id);
}
