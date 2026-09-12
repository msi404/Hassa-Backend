using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Title).HasMaxLength(200).IsRequired();
        builder.Property(p => p.TitleEn).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Currency).HasMaxLength(3);
        builder.Property(p => p.ImagePath).HasMaxLength(512);
        builder.Property(p => p.PremiumPlanId).HasMaxLength(128);
        builder.Property(p => p.IsSubscription).HasDefaultValue(false);

        builder.Property(p => p.Price).HasPrecision(18, 2);
        builder.Property(p => p.DiscountAmount).HasPrecision(18, 2);
        builder.Property(p => p.TaxAmount).HasPrecision(18, 2);
        builder.Property(p => p.CartLimit).HasPrecision(18, 2);

        builder.Property(p => p.CardActualPrice).HasPrecision(18, 2);
        builder.Property(p => p.CardCurrency).HasMaxLength(10);

        builder.HasOne(p => p.Brand)
            .WithMany(b => b.Products)
            .HasForeignKey(p => p.BrandId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.Platform)
            .WithMany(pl => pl.Products)
            .HasForeignKey(p => p.PlatformId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.CardsRegion)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CardsRegionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.ApiProductId);
        builder.HasIndex(p => new { p.Source, p.ApiProductId });
    }
}
