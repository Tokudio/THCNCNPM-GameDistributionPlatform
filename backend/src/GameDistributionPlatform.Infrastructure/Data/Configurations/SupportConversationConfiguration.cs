using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class SupportConversationConfiguration : IEntityTypeConfiguration<SupportConversation>
{
    public void Configure(EntityTypeBuilder<SupportConversation> builder)
    {
        builder.ToTable("SupportConversations", "dbo");
        builder.HasKey(conversation => conversation.Id);
        builder.Property(conversation => conversation.LastMessagePreview).HasMaxLength(200).IsRequired();
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(conversation => conversation.UserId)
            .OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(conversation => conversation.UserId).IsUnique();
        builder.HasIndex(conversation => conversation.LastMessageAt).IsDescending();
        builder.HasIndex(conversation => new { conversation.Status, conversation.LastMessageAt })
            .IsDescending(false, true);
    }
}

