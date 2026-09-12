using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class BeinConnectSubscriptionConfiguration : IEntityTypeConfiguration<BeinConnectSubscription>
{
    public void Configure(EntityTypeBuilder<BeinConnectSubscription> builder)
    {
        builder.ToTable("BeinConnectSubscriptions");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.PlanId).HasMaxLength(64).IsRequired();
        builder.Property(s => s.ClientName).HasMaxLength(256).IsRequired();
        builder.Property(s => s.FirstName).HasMaxLength(128).IsRequired();
        builder.Property(s => s.LastName).HasMaxLength(128).IsRequired();
        builder.Property(s => s.PhoneNumber).HasMaxLength(32).IsRequired();
        builder.Property(s => s.SubscriptionResponseJson).HasColumnType("jsonb");

        builder.HasOne(s => s.OrderItem)
            .WithMany()
            .HasForeignKey(s => s.OrderItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One activation per order item, ever - matches the "exactly one unit, one-shot
        // activation" rule enforced in BeinConnectService.ActivateAsync.
        builder.HasIndex(s => s.OrderItemId)
            .IsUnique()
            .HasFilter("NOT \"IsDeleted\"");
    }
}
