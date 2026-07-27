using Hassa_Backend.Models.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.ToTable("Deliveries");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Provider).HasMaxLength(64);
        builder.Property(d => d.ExternalReference).HasMaxLength(128);
        builder.Property(d => d.Notes).HasMaxLength(1024);
    }
}
