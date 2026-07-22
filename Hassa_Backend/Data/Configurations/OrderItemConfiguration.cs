using Hassa_Backend.Models.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("OrderItems");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.ServiceCode).HasMaxLength(64).IsRequired();
        builder.Property(i => i.ExternalItemId).HasMaxLength(128).IsRequired();
        builder.Property(i => i.Name).HasMaxLength(256).IsRequired();
        builder.Property(i => i.Currency).HasMaxLength(3).IsRequired();

        builder.Property(i => i.UnitPrice).HasPrecision(18, 2);
        builder.Property(i => i.Subtotal).HasPrecision(18, 2);
        builder.Property(i => i.DiscountAmount).HasPrecision(18, 2);
        builder.Property(i => i.TaxAmount).HasPrecision(18, 2);
        builder.Property(i => i.TotalPrice).HasPrecision(18, 2);

        builder.HasIndex(i => i.OrderId);
    }
}
