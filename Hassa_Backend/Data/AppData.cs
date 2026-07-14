using System.Linq.Expressions;
using Hassa_Backend.Models.Entities;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Data
{
    public class AppData : IdentityDbContext<User, ApplicationRole, Guid>
    {
        public AppData(DbContextOptions<AppData> options) : base(options) { }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                if (!typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
                    continue;

                var parameter = Expression.Parameter(entityType.ClrType, "e");
                var isDeleted = Expression.Property(parameter, nameof(BaseEntity.IsDeleted));
                var notDeleted = Expression.Not(isDeleted);
                var lambda = Expression.Lambda(notDeleted, parameter);

                builder.Entity(entityType.ClrType).HasQueryFilter(lambda);
            }
        }

        public DbSet<Product>? Products { get; set; }
        public DbSet<Order>? Orders { get; set; }
        public DbSet<Payment>? Payments { get; set; }
        public DbSet<Delivery>? Deliveries { get; set; }
        public DbSet<OrderItem>? OrderItems { get; set; }
        public DbSet<Pricing>? Pricings { get; set; }
        public DbSet<Promotion>? Promotions { get; set; }
        public DbSet<Permission>? Permissions { get; set; }
        public DbSet<RolePermission>? RolePermissions { get; set; }
        public DbSet<Province>? Provinces { get; set; }
        public DbSet<Region>? Regions { get; set; }
        public DbSet<User>? Users { get; set; }
        public DbSet<UserRole>? UserRoles { get; set; }
        public DbSet<ClientAddress>? ClientAddresses { get; set; }
        public DbSet<ApplicationRole>? ApplicationRoles { get; set; }
        public DbSet<Brand>? Brands { get; set; }
        public DbSet<Platform>? Platforms { get; set; }
        public DbSet<CardsRegion>? CardsRegions { get; set; }
    }
}
