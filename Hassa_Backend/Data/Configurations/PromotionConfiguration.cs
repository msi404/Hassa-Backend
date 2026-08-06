using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("Promotions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.PromoCode).HasMaxLength(64).IsRequired();
        builder.Property(p => p.DiscountAmount).HasPrecision(18, 2);
        builder.Property(p => p.StartAt).HasColumnType("timestamp with time zone");
        builder.Property(p => p.EndAt).HasColumnType("timestamp with time zone");

        builder.HasIndex(p => p.PromoCode).IsUnique();
    }
}
