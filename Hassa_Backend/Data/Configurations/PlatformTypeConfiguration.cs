using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class PlatformTypeConfiguration : IEntityTypeConfiguration<PlatformType>
{
    public void Configure(EntityTypeBuilder<PlatformType> builder)
    {
        builder.ToTable("PlatformTypes");
        builder.HasKey(type => type.Id);

        builder.Property(type => type.Name).HasMaxLength(200).IsRequired();
        builder.Property(type => type.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(type => type.ImagePath).HasMaxLength(512);
        builder.Property(type => type.OrderIndex).HasDefaultValue(0);

        builder.HasIndex(type => type.NameEn);
        builder.HasIndex(type => new { type.OrderIndex, type.Id });
    }
}
