using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications", "dbo", table =>
            table.HasCheckConstraint("CK_Notifications_ReadState", "([IsRead] = 0 AND [ReadAtUtc] IS NULL) OR ([IsRead] = 1 AND [ReadAtUtc] IS NOT NULL)"));
        builder.HasKey(notification => notification.Id);
        builder.Property(notification => notification.Title).HasMaxLength(150).IsRequired();
        builder.Property(notification => notification.Message).HasMaxLength(500).IsRequired();
        builder.Property(notification => notification.TargetUrl).HasMaxLength(300);
        builder.Property(notification => notification.EventKey).HasMaxLength(200);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(notification => notification.UserId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(notification => new { notification.UserId, notification.CreatedAtUtc, notification.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(notification => new { notification.UserId, notification.IsRead });
        builder.HasIndex(notification => new { notification.UserId, notification.EventKey }).IsUnique()
            .HasFilter("[EventKey] IS NOT NULL");
    }
}
