using GameDistributionPlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameDistributionPlatform.Infrastructure.Data.Configurations;

public sealed class AiKnowledgeChunkConfiguration : IEntityTypeConfiguration<AiKnowledgeChunk>
{
    public void Configure(EntityTypeBuilder<AiKnowledgeChunk> builder)
    {
        builder.ToTable("AiKnowledgeChunks", "dbo", table =>
        {
            table.HasCheckConstraint("CK_AiKnowledgeChunks_Source", "[SourceType] IN ('Game', 'Guide') AND [Ordinal] >= 0");
            table.HasCheckConstraint("CK_AiKnowledgeChunks_Dimensions", "[EmbeddingDimensions] BETWEEN 8 AND 1536");
        });
        builder.HasKey(chunk => chunk.Id);
        builder.Property(chunk => chunk.SourceType).HasMaxLength(10).IsUnicode(false);
        builder.Property(chunk => chunk.Title).HasMaxLength(200);
        builder.Property(chunk => chunk.Content).HasMaxLength(1100);
        builder.Property(chunk => chunk.SourceUrl).HasMaxLength(250);
        builder.Property(chunk => chunk.ContentHash).HasMaxLength(64).IsUnicode(false);
        builder.Property(chunk => chunk.EmbeddingModel).HasMaxLength(100).IsUnicode(false);
        builder.Property(chunk => chunk.EmbeddingData).HasMaxLength(6144);
        builder.HasIndex(chunk => new { chunk.SourceType, chunk.SourceId, chunk.Ordinal }).IsUnique();
        builder.HasIndex(chunk => new { chunk.EmbeddingModel, chunk.EmbeddingDimensions });
    }
}
