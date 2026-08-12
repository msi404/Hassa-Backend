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
        builder.Property(m => m.Token).HasMaxLength(256);

        builder.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(m => m.UserId);
    }
}
