using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class BannerConfiguration : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> builder)
    {
        builder.ToTable("Banners", table =>
            table.HasCheckConstraint("CK_Banners_Location", "\"Location\" IN (0, 1)"));
        builder.HasKey(banner => banner.Id);

        builder.Property(banner => banner.Title).HasMaxLength(200).IsRequired();
        builder.Property(banner => banner.TitleEn).HasMaxLength(200).IsRequired();
        builder.Property(banner => banner.Description).HasMaxLength(1000).IsRequired();
        builder.Property(banner => banner.DescriptionEn).HasMaxLength(1000).IsRequired();
        builder.Property(banner => banner.ImagePath).HasMaxLength(512).IsRequired();
        builder.Property(banner => banner.ImageMobilePath).HasMaxLength(512).IsRequired();
        builder.Property(banner => banner.Path).IsRequired();
        builder.Property(banner => banner.Location).HasConversion<int>().IsRequired();

        builder.HasIndex(banner => banner.Location);
    }
}
