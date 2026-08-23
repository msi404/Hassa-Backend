using Hassa_Backend.Models.Entities.UserManagment;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hassa_Backend.Data.Configurations;

public sealed class UserPaymentMethodConfiguration : IEntityTypeConfiguration<UserPaymentMethod>
{
    public void Configure(EntityTypeBuilder<UserPaymentMethod> builder)
    {
        builder.ToTable("UserPaymentMethods");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.LastFour).HasMaxLength(4);
        builder.Property(m => m.CardBrand).HasMaxLength(32);
        // Encrypted (IDataProtection) payload, not a raw token - needs more room than a raw one would.
        builder.Property(m => m.Token).HasMaxLength(2048);
        builder.Property(m => m.TokenFingerprint).HasMaxLength(64);
        builder.Property(m => m.TokenType).HasMaxLength(16);
        builder.Property(m => m.ProviderReference).HasMaxLength(64);
        builder.Property(m => m.FailureReason).HasMaxLength(512);

        builder.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => m.UserId);
        builder.HasIndex(m => m.UserId, "UX_UserPaymentMethods_OneActiveDefault")
            .IsUnique()
            .HasFilter("\"IsDefault\" = TRUE AND \"IsDeleted\" = FALSE AND \"Status\" = 0");
        builder.HasIndex(m => new { m.Provider, m.ProviderReference })
            .IsUnique()
            .HasFilter("\"ProviderReference\" IS NOT NULL AND \"ProviderReference\" <> '' AND \"IsDeleted\" = FALSE");
        builder.HasIndex(m => new { m.UserId, m.Provider, m.TokenFingerprint })
            .HasFilter("\"TokenFingerprint\" IS NOT NULL AND \"IsDeleted\" = FALSE");
    }
}
