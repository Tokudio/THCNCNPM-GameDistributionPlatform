using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> builder)
    {
        builder.ToTable("Wallets", "dbo", table =>
        {
            table.HasCheckConstraint("CK_Wallets_Currency", "[Currency] = 'VND'");
            table.HasCheckConstraint("CK_Wallets_Balance", "CAST([Balance] AS decimal(18,2)) >= 0");
            table.HasCheckConstraint("CK_Wallets_LastSequence", "[LastSequence] >= 0");
            table.HasCheckConstraint("CK_Wallets_Status", "[Status] IN (0, 1)");
        });
        builder.HasKey(wallet => wallet.Id);
        builder.Property(wallet => wallet.Currency).IsRequired().IsUnicode(false).HasMaxLength(3);
        builder.Property(wallet => wallet.Balance).HasPrecision(18, 2);
        builder.Property(wallet => wallet.RowVersion).IsConcurrencyToken();
        builder.HasIndex(wallet => new { wallet.UserId, wallet.Currency }).IsUnique();
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(wallet => wallet.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
