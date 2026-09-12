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

            builder.ApplyConfigurationsFromAssembly(typeof(AppData).Assembly);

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

        public override int SaveChanges()
        {
            ApplySoftDelete();
            return base.SaveChanges();
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            ApplySoftDelete();
            return base.SaveChangesAsync(cancellationToken);
        }

        private void ApplySoftDelete()
        {
            foreach (var entry in ChangeTracker.Entries<BaseEntity>())
            {
                if (entry.State != EntityState.Deleted)
                    continue;

                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAt = DateTime.UtcNow;
            }
        }

        public DbSet<Order> Orders { get; set; } = default!;
        public DbSet<OrderItem> OrderItems { get; set; } = default!;
        public DbSet<Payment> Payments { get; set; } = default!;
        public DbSet<PaymentTransaction> PaymentTransactions { get; set; } = default!;
        public DbSet<Permission> Permissions { get; set; } = default!;
        public DbSet<RolePermission> RolePermissions { get; set; } = default!;
        public DbSet<Province> Provinces { get; set; } = default!;
        public DbSet<Region> Regions { get; set; } = default!;
        public DbSet<ClientAddress> ClientAddresses { get; set; } = default!;
        public DbSet<UserPaymentMethod> UserPaymentMethods { get; set; } = default!;
        public DbSet<ApplicationRole> ApplicationRoles { get; set; } = default!;
        public DbSet<RefreshToken> RefreshTokens { get; set; } = default!;

        public DbSet<Brand> Brands { get; set; } = default!;
        public DbSet<Banner> Banners { get; set; } = default!;
        public DbSet<Platform> Platforms { get; set; } = default!;
        public DbSet<CardsRegion> CardsRegions { get; set; } = default!;
        public DbSet<Promotion> Promotions { get; set; } = default!;
        public DbSet<PromotionContext> PromotionContexts { get; set; } = default!;
        public DbSet<Product> Products { get; set; } = default!;
        public DbSet<BeinConnectSubscription> BeinConnectSubscriptions { get; set; } = default!;
        public DbSet<Delivery> Deliveries { get; set; } = default!;

        public DbSet<Offer> Offers { get; set; } = default!;
        public DbSet<OfferItem> OfferItems { get; set; } = default!;

        public DbSet<PlatformType> PlatformTypes { get; set; } = default!;

        public DbSet<BeinConnectSubscription> BeinConnectSubscriptions { get; set; } = default!;
    }
}
