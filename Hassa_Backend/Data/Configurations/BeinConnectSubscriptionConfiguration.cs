using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class BeinConnectSubscriptionConfiguration
    : IEntityTypeConfiguration<BeinConnectSubscription>
{
    public void Configure(EntityTypeBuilder<BeinConnectSubscription> builder)
    {
        builder.ToTable("BeinConnectSubscriptions");
        builder.HasKey(subscription => subscription.Id);

        builder.Property(subscription => subscription.FirstName)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(subscription => subscription.LastName)
            .HasMaxLength(100)
            .IsRequired();
        builder.Property(subscription => subscription.PhoneNumber)
            .HasMaxLength(20)
            .IsRequired();
        builder.HasOne(subscription => subscription.OrderItem)
            .WithOne(item => item.BeinConnectSubscription)
            .HasForeignKey<BeinConnectSubscription>(subscription => subscription.OrderItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(subscription => subscription.User)
            .WithMany()
            .HasForeignKey(subscription => subscription.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(subscription => subscription.OrderItemId)
            .IsUnique();
        builder.HasIndex(subscription => subscription.UserId);
    }
}
