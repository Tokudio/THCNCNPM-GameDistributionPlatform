namespace GameDistributionPlatform.Application.Ai;

public sealed class AiOptions
{
    public const int DefaultMaxIndexedChunks = 5000;
    public const int DefaultMaxCatalogScanGames = 2000;
    public const int DefaultEmbedBatchSize = 50;

    public string Provider { get; set; } = "OpenAI";
    public string? ApiKey { get; set; }
    public bool FreeTierConfirmed { get; set; }
    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
    public string EmbeddingModelVersion { get; set; } = "v1";
    public string ChatModel { get; set; } = "gpt-5.4-mini";
    public int Dimensions { get; set; } = 512;
    public int TopK { get; set; } = 4;
    public int CandidateTopK { get; set; } = 20;
    public int MaxIndexedChunks { get; set; } = DefaultMaxIndexedChunks;
    public int MaxCatalogScanGames { get; set; } = DefaultMaxCatalogScanGames;
    public int EmbedBatchSize { get; set; } = DefaultEmbedBatchSize;
    public int ReindexMaxRetries { get; set; } = 2;
    public int ReindexRetryBaseDelayMs { get; set; } = 1500;
    public bool UseReranking { get; set; } = true;
    public RagRetrievalMode RetrievalMode { get; set; } = RagRetrievalMode.HybridWithFilter;
    public double MinimumSimilarity { get; set; } = 0.35;
    public int ChatPerHour { get; set; } = 30;
    public int ChatRateLimitPerMinute { get; set; } = 4;
    public int ChatRateLimitWindowSeconds { get; set; } = 60;
    public bool EnableVectorSearch { get; set; } = true;
    public bool EnableResponseCache { get; set; } = true;
    public int RrfK { get; set; } = 60;
    public int EmbeddingTimeoutSeconds { get; set; } = 4;
    public int ResponseCacheMinutes { get; set; } = 5;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
    public string EmbeddingIdentity => $"{Provider}:{EmbeddingModel}";
    /// <summary>
    /// Version-stamped key persisted in SQL AiKnowledgeChunks.EmbeddingModel (0 migrations)
    /// to prevent silent cross-version embedding drift across restarts.
    /// </summary>
    public string EmbeddingStorageIdentity => $"{Provider}:{EmbeddingModel}@{EmbeddingModelVersion}";
    public EmbeddingVersionInfo CurrentEmbeddingVersion(DateTime? embeddedAtUtc = null) =>
        new(EmbeddingIdentity, EmbeddingModelVersion, Dimensions, embeddedAtUtc ?? DateTime.UtcNow);

    public void Validate()
    {
        if (Provider is not ("OpenAI" or "Gemini") ||
            !ValidModel(EmbeddingModel) || EmbeddingIdentity.Length > 100 ||
            !ValidModel(EmbeddingModelVersion) || EmbeddingStorageIdentity.Length > 100 ||
            !ValidModel(ChatModel) ||
            Dimensions is < 8 or > 1536 || TopK is < 1 or > 10 ||
            CandidateTopK is < 1 or > 100 ||
            MaxIndexedChunks is < 10 or > 50_000 ||
            MaxCatalogScanGames is < 10 or > 20_000 ||
            EmbedBatchSize is < 1 or > 100 ||
            ReindexMaxRetries is < 0 or > 5 ||
            ReindexRetryBaseDelayMs is < 0 or > 15_000 ||
            MinimumSimilarity is < 0.1 or > 0.95 || !double.IsFinite(MinimumSimilarity) ||
            ChatPerHour is < 1 or > 120 ||
            ChatRateLimitPerMinute is < 1 or > 1000 ||
            ChatRateLimitWindowSeconds is < 1 or > 3600 ||
            RrfK is < 1 or > 1000 ||
            EmbeddingTimeoutSeconds is < 1 or > 30 ||
            ResponseCacheMinutes is < 1 or > 60)
            throw new InvalidOperationException("Invalid AI settings.");
    }

    private static bool ValidModel(string model) => !string.IsNullOrWhiteSpace(model) && model.Length <= 100 &&
        model.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');

    public void RequireProvider()
    {
        if (!IsConfigured)
            throw new AiException(503, "ai_not_configured", "AI chưa được cấu hình.");
        if (Provider == "Gemini" && ApiKey!.Trim().Any(character => !char.IsAscii(character) || char.IsWhiteSpace(character) || char.IsControl(character)))
            throw new AiException(503, "ai_provider_credentials", "Cấu hình nhà cung cấp AI không được chấp nhận.");
        if (Provider == "Gemini" && !FreeTierConfirmed)
            throw new AiException(503, "ai_provider_access", "Quyền truy cập Gemini chưa được xác nhận.");
    }
}
