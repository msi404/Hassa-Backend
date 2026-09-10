using Hassa_Backend.Models.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.OrderNumber).HasMaxLength(64);
        builder.Property(o => o.Currency).HasMaxLength(3).IsRequired();
        builder.Property(o => o.ExternalReference).HasMaxLength(128);
        builder.Property(o => o.RecipientName).HasMaxLength(150);
        builder.Property(o => o.PhoneNumber).HasMaxLength(32);
        builder.Property(o => o.AdditionalPhoneNumber).HasMaxLength(32);
        builder.Property(o => o.Note).HasMaxLength(500);

        builder.Property(o => o.Subtotal).HasPrecision(18, 2);
        builder.Property(o => o.DiscountAmount).HasPrecision(18, 2);
        builder.Property(o => o.PromotionDiscountAmount).HasPrecision(18, 2);
        builder.Property(o => o.OfferDiscountAmount).HasPrecision(18, 2);
        builder.Property(o => o.TaxAmount).HasPrecision(18, 2);
        builder.Property(o => o.DeliveryFee).HasPrecision(18, 2);
        builder.Property(o => o.TotalAmount).HasPrecision(18, 2);

        builder.HasOne(o => o.User)
            .WithMany()
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(o => o.DeliveryAddress)
            .WithMany()
            .HasForeignKey(o => o.DeliveryAddressId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(o => o.OrderItems)
            .WithOne(i => i.Order)
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(o => o.PaymentTransactions)
            .WithOne(t => t.Order)
            .HasForeignKey(t => t.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict (not Cascade) on these three: Payment already cascades from its own
        // OrderId FK, and EF/Postgres can't have more than one cascade path onto Order.
        builder.HasOne(o => o.Payment)
            .WithMany()
            .HasForeignKey(o => o.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(o => o.Promotion)
            .WithMany(p => p.Orders)
            .HasForeignKey(o => o.PromotionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(o => o.Offer)
            .WithMany(o => o.Orders)
            .HasForeignKey(o => o.OfferId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(o => o.Delivery)
            .WithMany()
            .HasForeignKey(o => o.DeliveryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(o => o.OrderNumber);
        builder.HasIndex(o => o.UserId);
    }
}
