using Hassa_Backend.Entities.Models;
using Hassa_Backend.Repositories;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Data;

public class RepositoryContext(DbContextOptions<RepositoryContext> contextOptions) : IdentityDbContext<User>(contextOptions)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfiguration(new RoleConfiguration());
    }

    private DbSet<Product>? Products { get; set; }
    private DbSet<Order>? Orders { get; set; }
    private DbSet<Payment>? Payments { get; set; }
    private DbSet<Delivery>? Deliveries { get; set; }
    private DbSet<OrderItem>? OrderItems { get; set; }
    private DbSet<Pricing>? Pricings { get; set; }
    private DbSet<Promotion>? Promotions { get; set; }
}