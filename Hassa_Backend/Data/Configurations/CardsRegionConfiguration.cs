using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class CardsRegionConfiguration : IEntityTypeConfiguration<CardsRegion>
{
    public void Configure(EntityTypeBuilder<CardsRegion> builder)
    {
        builder.ToTable("CardsRegions");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(c => c.ImagePath).HasMaxLength(512);
    }
}
