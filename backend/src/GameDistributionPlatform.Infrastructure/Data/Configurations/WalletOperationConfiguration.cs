using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class WalletOperationConfiguration : IEntityTypeConfiguration<WalletOperation>
{
    public void Configure(EntityTypeBuilder<WalletOperation> builder)
    {
        builder.ToTable("WalletOperations", "dbo", table =>
        {
            table.HasCheckConstraint("CK_WalletOperations_Type", "[Operation] IN (0, 1, 2, 3, 4, 5)");
            table.HasCheckConstraint("CK_WalletOperations_Receipt", """
                [FingerprintVersion] > 0 AND [ReceiptVersion] > 0 AND [HttpStatus] BETWEEN 200 AND 599
                """);
        });
        builder.HasKey(operation => operation.Id);
        builder.Property(operation => operation.RequestHash).IsRequired().HasMaxLength(32).IsFixedLength();
        builder.Property(operation => operation.OutcomeCode).IsRequired().IsUnicode(false).HasMaxLength(64);
        builder.HasIndex(operation => new { operation.ActorUserId, operation.Operation, operation.IdempotencyKey }).IsUnique();
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(operation => operation.ActorUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
