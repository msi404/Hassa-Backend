using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class PromotionContextConfiguration : IEntityTypeConfiguration<PromotionContext>
{
    public void Configure(EntityTypeBuilder<PromotionContext> builder)
    {
        builder.ToTable("PromotionContexts");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.ContextIds).HasColumnType("uuid[]").IsRequired();
        builder.Property(c => c.PhoneNumbers).HasColumnType("text[]").IsRequired();

        builder.HasIndex(c => c.PromotionId).IsUnique();
        builder.HasIndex(c => c.ContextIds).HasMethod("gin");
        builder.HasIndex(c => c.PhoneNumbers).HasMethod("gin");

        builder.HasOne(c => c.Promotion)
            .WithOne(p => p.Context)
            .HasForeignKey<PromotionContext>(c => c.PromotionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
