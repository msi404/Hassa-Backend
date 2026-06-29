using System.Linq.Expressions;
using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Repositories;

public abstract class RepositoryBase<T>(RepositoryContext repositoryContext) : IRepositoryBase<T> where T : class
{
    public IQueryable<T> FindAll(bool trackChanges)
    {
        return trackChanges
            ? repositoryContext.Set<T>()
            : repositoryContext.Set<T>().AsNoTracking();
    }

    public IQueryable<T> FindByCondition(
        Expression<Func<T, bool>> expression,
        bool trackChanges)
    {
        return trackChanges
            ? repositoryContext.Set<T>().Where(expression)
            : repositoryContext.Set<T>()
                .Where(expression)
                .AsNoTracking();
    }

    public void Create(T entity)
    {
        repositoryContext.Set<T>().Add(entity);
    }

    public void Update(T entity)
    {
        repositoryContext.Set<T>().Update(entity);
    }

    public void Delete(T entity)
    {
        repositoryContext.Set<T>().Remove(entity);
    }
}