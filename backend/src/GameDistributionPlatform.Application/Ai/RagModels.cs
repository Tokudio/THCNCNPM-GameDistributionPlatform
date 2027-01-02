namespace GameDistributionPlatform.Application.Ai;

public enum RagDocType
{
    Game,
    StoreGuide,
    Policy,
    CategoryOverview
}

public enum RagAccessGroup
{
    Public = 0,
    Authenticated = 1,
    Admin = 2
}

public enum RagRetrievalMode
{
    Bm25Only,
    DenseOnly,
    Hybrid,
    HybridWithFilter
}

public sealed record EmbeddingVersionInfo(
    string EmbeddingModel,
    string ModelVersion,
    int Dimension,
    DateTime EmbeddedAtUtc)
{
    public bool IsCompatibleWith(EmbeddingVersionInfo other) =>
        string.Equals(EmbeddingModel, other.EmbeddingModel, StringComparison.Ordinal) &&
        string.Equals(ModelVersion, other.ModelVersion, StringComparison.Ordinal) &&
        Dimension == other.Dimension;
}

public sealed record KnowledgeChunkMetadata(
    string ChunkId,
    Guid DocumentId,
    RagDocType DocType,
    string SourceType,
    string SourceUrl,
    string HeadingPath,
    IReadOnlyList<string> Categories,
    decimal? PriceVnd,
    string DocumentStatus,
    RagAccessGroup AccessGroup,
    string Version,
    DateTime UpdatedAtUtc,
    string? Slug = null);

public sealed record StructuredKnowledgeChunk(
    KnowledgeChunkMetadata Metadata,
    string Title,
    string EmbeddingContent,
    string ContentHash,
    int Ordinal,
    string? EnglishTitle = null,
    string? EnglishContent = null);

public sealed record RagQueryFilter(
    RagDocType? DocType = null,
    IReadOnlyList<string>? Categories = null,
    IReadOnlyList<string>? RequestedCategoryLabels = null,
    decimal? MinPriceVnd = null,
    decimal? MaxPriceVnd = null,
    bool ExcludeCategoryOverview = false,
    bool IsExplicitCatalogListing = false,
    RagAccessGroup MaxAccessGroup = RagAccessGroup.Public,
    bool IsMixedGameAndPolicyQuery = false)
{
    public IReadOnlyList<string> EffectiveCategories => Categories ?? [];
    public IReadOnlyList<string> EffectiveCategoryLabels => RequestedCategoryLabels ?? [];
    public bool HasMetadataConstraint =>
        DocType.HasValue ||
        EffectiveCategories.Count > 0 ||
        MinPriceVnd.HasValue ||
        MaxPriceVnd.HasValue ||
        ExcludeCategoryOverview;
}

public sealed record RagRetrievalOptions(
    RagRetrievalMode Mode = RagRetrievalMode.HybridWithFilter,
    bool UseReranking = true,
    int CandidateTopK = 20,
    int? FinalTopN = null,
    RagAccessGroup AccessGroup = RagAccessGroup.Public,
    bool IsEnglish = false,
    bool AllowLiveStoreSnapshot = false);

public sealed record RagRerankCandidate(
    StructuredKnowledgeChunk Chunk,
    double Bm25Score,
    double DenseScore,
    double RrfScore,
    int? LexicalRank,
    int? VectorRank);

public sealed record RagRerankResult(
    StructuredKnowledgeChunk Chunk,
    double RerankScore,
    double BaseRrfScore,
    int? LexicalRank,
    int? VectorRank);

public interface IRagReranker
{
    IReadOnlyList<RagRerankResult> Rerank(
        string query,
        RagQueryFilter filter,
        IReadOnlyList<RagRerankCandidate> candidates,
        int topN);
}

public interface IKnowledgeVectorStore
{
    EmbeddingVersionInfo? ActiveVersion { get; }
    void EnsureCompatibleVersion(EmbeddingVersionInfo expectedVersion);
    Task UpsertGameAsync(Guid gameId, CancellationToken cancellationToken = default);
    Task DeleteDocumentAsync(string sourceType, Guid documentId, CancellationToken cancellationToken = default);
    Task SyncCategoryAsync(Guid categoryId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

