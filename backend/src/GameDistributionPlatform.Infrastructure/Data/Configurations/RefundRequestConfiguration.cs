using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class RefundRequestConfiguration : IEntityTypeConfiguration<RefundRequest>
{
    public void Configure(EntityTypeBuilder<RefundRequest> builder)
    {
        builder.ToTable("RefundRequests", "dbo", table =>
        {
            table.HasCheckConstraint("CK_RefundRequests_Amount", "CAST([Amount] AS decimal(18,2)) > 0");
            table.HasCheckConstraint("CK_RefundRequests_Status", "[Status] IN (0, 1, 2)");
        });

        builder.HasKey(refund => refund.Id);
        builder.Property(refund => refund.Amount).HasPrecision(18, 2);
        builder.Property(refund => refund.Reason).HasMaxLength(500).IsRequired();
        builder.Property(refund => refund.AdminNote).HasMaxLength(500);

        builder.HasOne(refund => refund.Order)
            .WithMany()
            .HasForeignKey(refund => refund.OrderId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(refund => refund.Game)
            .WithMany()
            .HasForeignKey(refund => refund.GameId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(refund => refund.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(refund => refund.ReviewedByAdminId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(refund => new { refund.UserId, refund.CreatedAt }).IsDescending(false, true);
        builder.HasIndex(refund => new { refund.Status, refund.CreatedAt }).IsDescending(false, true);
        builder.HasIndex(refund => refund.OrderId)
            .IsUnique()
            .HasDatabaseName("IX_RefundRequests_OrderId_ActiveOrApproved")
            .HasFilter("[Status] IN (0, 1)");
    }
}

