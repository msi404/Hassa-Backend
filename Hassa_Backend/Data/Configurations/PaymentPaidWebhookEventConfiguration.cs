using Hassa_Backend.Models.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class PaymentPaidWebhookEventConfiguration : IEntityTypeConfiguration<PaymentPaidWebhookEvent>
{
    public void Configure(EntityTypeBuilder<PaymentPaidWebhookEvent> builder)
    {
        builder.ToTable("PaymentPaidWebhookEvents");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Payload).IsRequired();
        builder.HasOne<Payment>().WithOne().HasForeignKey<PaymentPaidWebhookEvent>(e => e.Id)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.DeliveredAt, e.NextAttemptAt });
    }
}
