using Hassa_Backend.Entities.Models;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Data;

public class RepositoryContext(DbContextOptions<RepositoryContext> contextOptions) : DbContext(contextOptions)
{
    private DbSet<Product>? Products { get; set; }
    private DbSet<Order>? Orders { get; set; }
    private DbSet<Payment>? Payments { get; set; }
    private DbSet<Delivery>? Deliveries { get; set; }
    private DbSet<OrderItem>? OrderItems { get; set; }
    private DbSet<Pricing>? Pricings { get; set; }
    private DbSet<Promotion>? Promotions { get; set; }
}