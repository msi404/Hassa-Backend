using Hassa_Backend.Models.Entities.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Provider).HasMaxLength(64).IsRequired();
        builder.Property(t => t.TransactionId).HasMaxLength(128).IsRequired();
        builder.Property(t => t.ProviderReference).HasMaxLength(128);
        builder.Property(t => t.Currency).HasMaxLength(3).IsRequired();
        builder.Property(t => t.Amount).HasPrecision(18, 2);
        builder.Property(t => t.FailureReason).HasMaxLength(1024);

        builder.HasIndex(t => t.OrderId);
        builder.HasIndex(t => t.TransactionId);
    }
}
