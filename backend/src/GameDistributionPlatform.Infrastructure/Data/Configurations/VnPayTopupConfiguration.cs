using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class VnPayTopupConfiguration : IEntityTypeConfiguration<VnPayTopup>
{
    public void Configure(EntityTypeBuilder<VnPayTopup> builder)
    {
        builder.ToTable("VnPayTopups", "dbo", table =>
        {
            table.HasCheckConstraint("CK_VnPayTopups_Money", "[Currency] = 'VND' AND [Amount] > 0 AND [Amount] <= 9999999999 AND [Amount] = FLOOR([Amount])");
            table.HasCheckConstraint("CK_VnPayTopups_State", """
                ([Status] = 0 AND [CompletedAtUtc] IS NULL AND [ProviderTransactionNo] IS NULL AND [CreditOperationId] IS NULL)
                OR ([Status] = 1 AND [CompletedAtUtc] IS NOT NULL AND [ProviderTransactionNo] IS NOT NULL AND [CreditOperationId] IS NOT NULL)
                OR ([Status] = 2 AND [CompletedAtUtc] IS NOT NULL AND [ProviderTransactionNo] IS NULL AND [CreditOperationId] IS NULL)
                """);
        });
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Amount).HasPrecision(18, 2);
        builder.Property(row => row.Currency).HasMaxLength(3).IsUnicode(false);
        builder.Property(row => row.Merchant).HasMaxLength(8).IsUnicode(false);
        builder.Property(row => row.ClientIp).HasMaxLength(45).IsUnicode(false);
        builder.Property(row => row.ProviderTransactionNo).HasMaxLength(15).IsUnicode(false);
        builder.HasIndex(row => new { row.UserId, row.CreatedAtUtc });
        builder.HasIndex(row => new { row.Merchant, row.ProviderTransactionNo })
            .IsUnique().HasFilter("[ProviderTransactionNo] IS NOT NULL");
        builder.HasIndex(row => row.CreditOperationId).IsUnique().HasFilter("[CreditOperationId] IS NOT NULL");
        builder.HasOne<WalletOperation>().WithMany().HasForeignKey(row => row.CreditOperationId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(row => row.UserId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Wallet>().WithMany().HasForeignKey(row => row.WalletId).OnDelete(DeleteBehavior.NoAction);
    }
}
