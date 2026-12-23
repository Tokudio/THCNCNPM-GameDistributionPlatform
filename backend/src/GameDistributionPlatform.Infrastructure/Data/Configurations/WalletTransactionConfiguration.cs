using GameDistributionPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> builder)
    {
        builder.ToTable("WalletTransactions", "dbo", table =>
        {
            table.HasCheckConstraint("CK_WalletTransactions_Sequence", "[Sequence] > 0");
            table.HasCheckConstraint("CK_WalletTransactions_Money", """
                CAST([Amount] AS decimal(18,2)) > 0 AND CAST([BalanceBefore] AS decimal(18,2)) >= 0
                AND CAST([BalanceAfter] AS decimal(18,2)) >= 0
                """);
            table.HasCheckConstraint("CK_WalletTransactions_SourceAndBalance", """
                ([Type] = 0 AND [TopupRequestId] IS NOT NULL AND [PaymentId] IS NULL AND [VnPayTopupId] IS NULL AND [RefundRequestId] IS NULL
                    AND CAST([BalanceAfter] AS decimal(18,2)) =
                        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))
                OR ([Type] = 1 AND [PaymentId] IS NOT NULL AND [TopupRequestId] IS NULL AND [VnPayTopupId] IS NULL AND [RefundRequestId] IS NULL
                    AND CAST([BalanceAfter] AS decimal(18,2)) =
                        CAST([BalanceBefore] AS decimal(18,2)) - CAST([Amount] AS decimal(18,2)))
                OR ([Type] = 2 AND [VnPayTopupId] IS NOT NULL AND [TopupRequestId] IS NULL AND [PaymentId] IS NULL AND [RefundRequestId] IS NULL
                    AND CAST([BalanceAfter] AS decimal(18,2)) =
                        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))
                OR ([Type] = 3 AND [RefundRequestId] IS NOT NULL AND [TopupRequestId] IS NULL AND [PaymentId] IS NULL AND [VnPayTopupId] IS NULL
                    AND CAST([BalanceAfter] AS decimal(18,2)) =
                        CAST([BalanceBefore] AS decimal(18,2)) + CAST([Amount] AS decimal(18,2)))
                """);
        });
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Amount).HasPrecision(18, 2);
        builder.Property(entry => entry.BalanceBefore).HasPrecision(18, 2);
        builder.Property(entry => entry.BalanceAfter).HasPrecision(18, 2);
        builder.HasIndex(entry => new { entry.WalletId, entry.Sequence }).IsUnique().IsDescending(false, true);
        builder.HasIndex(entry => entry.WalletOperationId).IsUnique();
        builder.HasIndex(entry => entry.TopupRequestId).IsUnique().HasFilter("[TopupRequestId] IS NOT NULL");
        builder.HasIndex(entry => entry.PaymentId).IsUnique().HasFilter("[PaymentId] IS NOT NULL");
        builder.HasIndex(entry => new { entry.WalletId, entry.Type, entry.PostedAtUtc });
        builder.HasOne<Wallet>().WithMany().HasForeignKey(entry => entry.WalletId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<WalletOperation>().WithMany().HasForeignKey(entry => entry.WalletOperationId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<WalletTopupRequest>().WithMany()
            .HasForeignKey(entry => new { entry.WalletId, entry.TopupRequestId })
            .HasPrincipalKey(topup => new { topup.WalletId, topup.Id }).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Payment>().WithMany().HasForeignKey(entry => entry.PaymentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(entry => entry.VnPayTopupId).IsUnique().HasFilter("[VnPayTopupId] IS NOT NULL");
        builder.HasOne<VnPayTopup>().WithMany().HasForeignKey(entry => new { entry.WalletId, entry.VnPayTopupId })
            .HasPrincipalKey(topup => new { topup.WalletId, topup.Id }).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(entry => entry.RefundRequestId).IsUnique().HasFilter("[RefundRequestId] IS NOT NULL");
        builder.HasOne<RefundRequest>().WithMany().HasForeignKey(entry => entry.RefundRequestId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
