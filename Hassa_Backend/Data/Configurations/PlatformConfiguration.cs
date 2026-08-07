using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class PlatformConfiguration : IEntityTypeConfiguration<Platform>
{
    public void Configure(EntityTypeBuilder<Platform> builder)
    {
        builder.ToTable("Platforms");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(p => p.ImagePath).HasMaxLength(512);
        builder.Property(p => p.Color1).HasMaxLength(16);
        builder.Property(p => p.Color2).HasMaxLength(16);
        builder.Property(p => p.PlatformApiId).HasMaxLength(64);

        // Self-referencing tree (categories/sub-platforms); Restrict so deleting a parent doesn't
        // cascade-delete its whole subtree.
        builder.HasOne(p => p.PlatformParant)
            .WithMany()
            .HasForeignKey(p => p.PlatformParantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.PlatformParantId);
        builder.HasIndex(p => p.PlatformApiId);

        builder.HasOne(p => p.PlatformType)
            .WithMany(type => type.Platforms)
            .HasForeignKey(p => p.PlatformTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.PlatformTypeId);
    }
}
