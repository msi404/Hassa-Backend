using Hassa_Backend.Entities.Models;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Data;

public class RepositoryContext(DbContextOptions<RepositoryContext> contextOptions) : DbContext(contextOptions)
{
    private DbSet<Product>? Products { get; set; }
}