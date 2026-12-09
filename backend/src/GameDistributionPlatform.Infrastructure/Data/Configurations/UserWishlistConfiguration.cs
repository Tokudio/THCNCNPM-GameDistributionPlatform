using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class UserWishlistConfiguration : IEntityTypeConfiguration<UserWishlist>
{
    internal const string PrimaryKeyName = "PK_UserWishlists";

    public void Configure(EntityTypeBuilder<UserWishlist> builder)
    {
        builder.ToTable("UserWishlists", "dbo");
        builder.HasKey(bookmark => new { bookmark.UserId, bookmark.GameId }).HasName(PrimaryKeyName);
        builder.Property(bookmark => bookmark.AddedAt).IsRequired().HasPrecision(7);

        builder.HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(bookmark => bookmark.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Game>().WithMany()
            .HasForeignKey(bookmark => bookmark.GameId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(bookmark => new { bookmark.UserId, bookmark.AddedAt, bookmark.GameId })
            .IsDescending(false, true, false);
        builder.HasIndex(bookmark => bookmark.GameId);
    }
}
