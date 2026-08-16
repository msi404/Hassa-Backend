using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class PaymentMethodTokenizationConfiguration : IEntityTypeConfiguration<PaymentMethodTokenization>
{
    public void Configure(EntityTypeBuilder<PaymentMethodTokenization> builder)
    {
        builder.ToTable("PaymentMethodTokenizations");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.ProviderReference).HasMaxLength(64);
        builder.Property(t => t.FailureReason).HasMaxLength(512);

        builder.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => t.UserId);
        builder.HasIndex(t => new { t.Provider, t.ProviderReference });
    }
}
