using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class CardIssuanceConfiguration : IEntityTypeConfiguration<CardIssuance>
{
    public void Configure(EntityTypeBuilder<CardIssuance> builder)
    {
        builder.ToTable("CardIssuances");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.BulkOrderId).HasMaxLength(128);
        builder.Property(c => c.ReferenceId).HasMaxLength(64);
        builder.Property(c => c.EncryptedSerial).HasMaxLength(2048);
        builder.Property(c => c.SerialCode).HasMaxLength(2048);
        builder.Property(c => c.ValidTo).HasMaxLength(64);

        builder.HasOne(c => c.OrderItem)
            .WithMany()
            .HasForeignKey(c => c.OrderItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.OrderId);
        builder.HasIndex(c => c.BulkOrderId);
        builder.HasIndex(c => new { c.OrderItemId, c.UnitIndex })
            .IsUnique()
            .HasFilter("NOT \"IsDeleted\"");
        builder.HasIndex(c => new { c.Source, c.BulkOrderId })
            .IsUnique()
            .HasFilter("\"Source\" = 1");
    }
}
