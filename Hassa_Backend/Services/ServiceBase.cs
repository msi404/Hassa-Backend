using FluentValidation;
using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.Entities;
using Hassa_Backend.Services.Interfaces;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public abstract class ServiceBase<TEntity, TDto, TCreateDto, TUpdateDto, TFilterDto>
    : IServiceBase<TDto, TCreateDto, TUpdateDto, TFilterDto>
    where TEntity : BaseEntity
    where TFilterDto : BaseFilter
{
    protected readonly IUnitOfWork UnitOfWork;
    private readonly IValidator<TCreateDto>? _createValidator;
    private readonly IValidator<TUpdateDto>? _updateValidator;

    protected IRepositoryBase<TEntity> Repository => UnitOfWork.Repository<TEntity>();

    protected ServiceBase(
        IUnitOfWork unitOfWork,
        IValidator<TCreateDto>? createValidator = null,
        IValidator<TUpdateDto>? updateValidator = null)
    {
        UnitOfWork = unitOfWork;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    protected virtual IQueryable<TEntity> Query(bool trackChanges) => Repository.FindAll(trackChanges);

    protected virtual IQueryable<TEntity> ApplyFilter(IQueryable<TEntity> query, TFilterDto filter)
    {
        if (filter.Id.HasValue)
            query = query.Where(e => e.Id == filter.Id.Value);

        if (filter.StartDate.HasValue)
            query = query.Where(e => e.CreatedAt >= filter.StartDate.Value);

        if (filter.EndDate.HasValue)
            query = query.Where(e => e.CreatedAt <= filter.EndDate.Value);

        return query;
    }

    protected virtual IQueryable<TEntity> ApplySearch(IQueryable<TEntity> query, string? term)
        => query.ApplySearch(term);

    protected virtual IQueryable<TEntity> ApplySort(IQueryable<TEntity> query, string? sortBy, string? sortDir)
        => query.ApplySort(sortBy, sortDir);

    // Filter-aware sort hook: lets a derived service honour additional ordering options carried
    // on its filter DTO. Defaults to the generic SortBy/SortDir behaviour.
    protected virtual IQueryable<TEntity> ApplySort(IQueryable<TEntity> query, TFilterDto filter)
        => ApplySort(query, filter.SortBy, filter.SortDir);

    public virtual async Task<PagedList<object>> GetAll(TFilterDto filter)
    {
        var query = ApplyFilter(Query(trackChanges: false), filter);
        query = ApplySearch(query, filter.Search);
        query = ApplySort(query, filter);

        var projected = query.ProjectToType<TDto>();
        var paged = await PagedList<TDto>.Create(projected, filter.PageNumber, filter.PageSize);
        var shaped = paged.Items.ShapeData(filter.Fields).ToList();
        return new PagedList<object>(shaped, paged.PageNumber, paged.PageSize, paged.TotalCount);
    }

    public virtual async Task<TDto?> GetById(Guid id)
        => await Query(trackChanges: false)
            .Where(e => e.Id == id)
            .ProjectToType<TDto>()
            .FirstOrDefaultAsync();

    public virtual async Task<TDto> Create(TCreateDto dto)
    {
        if (_createValidator is not null)
            await _createValidator.ValidateAndThrowAsync(dto);

        var entity = dto.Adapt<TEntity>()
            ?? throw new InvalidOperationException($"Failed to map {typeof(TCreateDto).Name} to {typeof(TEntity).Name}.");
        if (entity.Id == Guid.Empty) entity.Id = Guid.NewGuid();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UpdatedAt = null;
        entity.IsDeleted = false;
        entity.DeletedAt = null;

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Create(entity);
            return Task.CompletedTask;
        });
        return entity.Adapt<TDto>();
    }

    public virtual async Task<TDto?> Update(Guid id, TUpdateDto dto)
    {
        if (_updateValidator is not null)
            await _updateValidator.ValidateAndThrowAsync(dto);

        var entity = await Repository
            .FindByCondition(e => e.Id == id, trackChanges: true)
            .FirstOrDefaultAsync();
        if (entity is null) return default;

        dto.Adapt(entity);
        entity.Id = id;
        entity.UpdatedAt = DateTime.UtcNow;

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Update(entity);
            return Task.CompletedTask;
        });
        return entity.Adapt<TDto>();
    }

    public virtual async Task<bool> Delete(Guid id)
    {
        var entity = await Repository
            .FindByCondition(e => e.Id == id, trackChanges: true)
            .FirstOrDefaultAsync();
        if (entity is null) return false;

        entity.IsDeleted = true;
        entity.DeletedAt = DateTime.UtcNow;

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Update(entity);
            return Task.CompletedTask;
        });
        return true;
    }
}
