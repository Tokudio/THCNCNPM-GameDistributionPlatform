using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class GameReviewConfiguration : IEntityTypeConfiguration<GameReview>
{
    public void Configure(EntityTypeBuilder<GameReview> builder)
    {
        builder.ToTable("GameReviews", "dbo", table => table.HasCheckConstraint("CK_GameReviews_Rating", "[Rating] BETWEEN 1 AND 5"));
        builder.HasKey(review => review.Id);
        builder.Property(review => review.Comment).HasMaxLength(1000);
        builder.Property(review => review.CreatedAtUtc).HasConversion(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        builder.Property(review => review.UpdatedAtUtc).HasConversion(value => value,
            value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null);
        builder.Property(review => review.IsHidden).IsRequired().HasDefaultValue(false);
        builder.Property(review => review.ModerationNote).HasMaxLength(300);
        builder.Property(review => review.ModeratedAt).HasConversion(value => value,
            value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null);
        builder.HasOne<Game>().WithMany().HasForeignKey(review => review.GameId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(review => review.UserId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(review => new { review.UserId, review.GameId }).IsUnique();
        builder.HasIndex(review => new { review.GameId, review.CreatedAtUtc, review.Id }).IsDescending(false, true, true);
    }
}
