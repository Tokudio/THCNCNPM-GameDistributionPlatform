namespace GameDistributionPlatform.Domain.Entities;

public sealed class AiKnowledgeChunk
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string SourceType { get; init; } = string.Empty;
    public Guid SourceId { get; init; }
    public int Ordinal { get; init; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string EmbeddingModel { get; set; } = string.Empty;
    public int EmbeddingDimensions { get; set; }
    public byte[] EmbeddingData { get; set; } = [];
    public DateTime CreatedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; set; }
}
