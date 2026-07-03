using Hassa_Backend.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Data
{
    public class AppData : IdentityDbContext<User, ApplicationRole, Guid>
    {
        public AppData(DbContextOptions<AppData> options) : base(options) { }
        
        private DbSet<Product>? Products { get; set; }
        private DbSet<Order>? Orders { get; set; }
        private DbSet<Payment>? Payments { get; set; }
        private DbSet<Delivery>? Deliveries { get; set; }
        private DbSet<OrderItem>? OrderItems { get; set; }
        private DbSet<Pricing>? Pricings { get; set; }
        private DbSet<Promotion>? Promotions { get; set; }
        private DbSet<Permission>? Permissions { get; set; }
        private DbSet<RolePermission>? RolePermissions { get; set; }
        private DbSet<Province>? Provinces { get; set; }
        private DbSet<Region>? Regions { get; set; }
        private DbSet<Role>? Roles { get; set; }
        private DbSet<User>? Users { get; set; }
        private DbSet<UserRole>? UserRoles { get; set; }
        private DbSet<ClientAddress>? ClientAddresses { get; set; }
        private DbSet<ApplicationRole>? ApplicationRoles { get; set; }
        private DbSet<Brand>? Brands { get; set; }
        private DbSet<Platform>? Platforms { get; set; }
        private DbSet<CardsRegion>? CardsRegions { get; set; }
        private DbSet<Card>? Cards { get; set; }
    }
}
