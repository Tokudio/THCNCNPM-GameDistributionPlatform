using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class WalletTopupRequestConfiguration : IEntityTypeConfiguration<WalletTopupRequest>
{
    public void Configure(EntityTypeBuilder<WalletTopupRequest> builder)
    {
        builder.ToTable("WalletTopupRequests", "dbo", table =>
        {
            table.HasCheckConstraint("CK_WalletTopupRequests_Amount", """
                CAST([Amount] AS decimal(18,2)) > 0 AND
                CAST([Amount] AS decimal(18,2)) = CAST([Amount] AS bigint)
                """);
            table.HasCheckConstraint("CK_WalletTopupRequests_Decision", """
                ([Status] = 0 AND [ReviewedAtUtc] IS NULL AND [ReviewedByUserId] IS NULL AND [RejectionReason] IS NULL)
                OR ([Status] IN (1, 2) AND [ReviewedAtUtc] IS NOT NULL AND [ReviewedAtUtc] >= [RequestedAtUtc]
                    AND [ReviewedByUserId] IS NOT NULL
                    AND (([Status] = 1 AND [RejectionReason] IS NULL)
                        OR ([Status] = 2 AND [RejectionReason] IS NOT NULL AND TRIM([RejectionReason]) <> '')))
                """);
        });
        builder.HasKey(topup => topup.Id);
        builder.HasAlternateKey(topup => new { topup.WalletId, topup.Id });
        builder.Property(topup => topup.Amount).HasPrecision(18, 2);
        builder.Property(topup => topup.RejectionReason).HasMaxLength(WalletTopupRequest.MaximumReasonLength);
        builder.HasOne<Wallet>().WithMany().HasForeignKey(topup => topup.WalletId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(topup => topup.ReviewedByUserId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(topup => new { topup.WalletId, topup.RequestedAtUtc, topup.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(topup => new { topup.Status, topup.RequestedAtUtc, topup.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(topup => new { topup.RequestedAtUtc, topup.Id }).IsDescending();
    }
}
