using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class PasswordResetOtpConfiguration : IEntityTypeConfiguration<PasswordResetOtp>
{
    public void Configure(EntityTypeBuilder<PasswordResetOtp> builder)
    {
        builder.ToTable("PasswordResetOtps", "dbo");
        builder.HasKey(otp => otp.Id);
        builder.Property(otp => otp.Email).HasMaxLength(256).IsRequired();
        builder.Property(otp => otp.OtpHash).HasMaxLength(128).IsRequired();
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(otp => otp.UserId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(otp => new { otp.Email, otp.CreatedAt }).IsDescending(false, true);
        builder.HasIndex(otp => otp.UserId);
    }
}

