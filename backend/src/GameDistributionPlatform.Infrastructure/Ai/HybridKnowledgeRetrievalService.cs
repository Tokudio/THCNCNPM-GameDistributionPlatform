using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed record HybridRetrievalBreakdown(
    IReadOnlyList<KnowledgeContext> Contexts,
    IReadOnlyList<string> LexicalTopKKeys,
    IReadOnlyList<string> VectorTopKKeys,
    IReadOnlyList<string> HybridTopKKeys,
    bool VectorSearchUsed);

/// <summary>
/// Hybrid RAG Retrieval Service combining:
/// - Layer 1 versioned document snapshot cache (invalidated immediately when Games/Categories change)
/// - Pure C# Okapi BM25 lexical retrieval (Vietnamese accented + diacritic-folded)
/// - In-memory dense semantic retrieval (Gemini embedContent cached by ContentHash, graceful fallback on failure)
/// - Reciprocal Rank Fusion (RRF, k = 60) with minimum relevance filtering
/// </summary>
public sealed class HybridKnowledgeRetrievalService(
    AppDbContext db,
    AiOptions options,
    IMemoryCache cache,
    IAiKnowledgeCacheInvalidator cacheInvalidator,
    InMemoryEmbeddingIndex embeddingIndex,
    ITextEmbeddingProvider? embeddingProvider = null,
    ILogger<HybridKnowledgeRetrievalService>? logger = null) : IKnowledgeRetrievalService
{
    private const int ContextLimit = 4500;
    private const double MinBm25Score = 0.65;

    private static readonly MemoryCacheEntryOptions DocumentSnapshotOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
    };

    private sealed record CachedKnowledgePart(
        string Key,
        KnowledgePart Part,
        PublicGame? Game,
        bool IsCategoryGuide);

    private sealed record KnowledgeSnapshot(
        long Version,
        string CategoryGuideContent,
        IReadOnlyDictionary<string, CachedKnowledgePart> PartsByKey,
        IReadOnlyList<Bm25Document> Bm25Documents,
        IReadOnlyList<IndexedDocument> IndexedDocuments);

    public async Task<IReadOnlyList<KnowledgeContext>> RetrieveAsync(string question, CancellationToken cancellationToken)
    {
        var breakdown = await EvaluateRetrievalAsync(question, cancellationToken);
        return breakdown.Contexts;
    }

    public async Task<HybridRetrievalBreakdown> EvaluateRetrievalAsync(string question, CancellationToken cancellationToken)
    {
        KnowledgeSnapshot snapshot;
        using (new AiStageTiming(logger, "hybrid_doc_snapshot"))
            snapshot = await GetOrLoadSnapshotAsync(cancellationToken);

        if (snapshot.PartsByKey.Count == 0)
            return new([], [], [], [], false);

        // 1. Lexical branch: Okapi BM25
        IReadOnlyList<Bm25Hit> bm25Raw;
        using (new AiStageTiming(logger, "bm25_rank"))
            bm25Raw = Bm25Scorer.Score(question, snapshot.Bm25Documents);

        var lexicalHits = FilterLexicalHits(question, bm25Raw);
        var lexicalKeys = lexicalHits.Select(hit => hit.Key).ToArray();

        // 2. Semantic branch: In-memory dense cosine similarity (safe fallback to empty if disabled/failing)
        IReadOnlyList<VectorHit> vectorHits;
        using (new AiStageTiming(logger, "vector_rank"))
            vectorHits = await embeddingIndex.SearchAsync(
                question, snapshot.IndexedDocuments, embeddingProvider, cancellationToken);

        var vectorKeys = vectorHits.Select(hit => hit.Key).ToArray();
        var vectorUsed = vectorKeys.Length > 0;

        // 3. RRF Fusion (or BM25-only when vector branch has no hits)
        IReadOnlyList<RrfCandidate> fused;
        using (new AiStageTiming(logger, "rrf_fusion"))
            fused = RrfFusion.Fuse(lexicalKeys, vectorKeys, options.RrfK);

        if (fused.Count == 0)
            return new([], [], [], [], vectorUsed);

        // 4. Construct bounded Top-K contexts
        using var constructionTiming = new AiStageTiming(logger, "context_construction");
        var results = new List<KnowledgeContext>(options.TopK);
        var selectedKeys = new List<string>(options.TopK);
        var length = 0;

        foreach (var candidate in fused)
        {
            if (!snapshot.PartsByKey.TryGetValue(candidate.Key, out var entry))
                continue;

            var part = entry.Part;
            var document = part.Document;
            var content = document.Type == KnowledgeCatalog.Game && entry.Game is not null
                ? part.Content + "\n" + KnowledgeCatalog.CurrentPrice(entry.Game)
                : part.Content;

            // At most 2 chunks per source URL so recommendations can surface diverse games
            if (results.Count(item => item.Source.Url == document.Url && item.Source.Title == document.Title) == 2 ||
                length + content.Length + document.Title.Length > ContextLimit)
            {
                continue;
            }

            var version = entry.Game is not null
                ? Version(entry.Game)
                : entry.IsCategoryGuide ? snapshot.CategoryGuideContent : null;

            results.Add(new KnowledgeContext(
                new ChatSource(document.Title, document.Url, document.Type),
                content,
                document.Type == KnowledgeCatalog.Game ? entry.Game?.Id : null,
                version));
            selectedKeys.Add(candidate.Key);
            length += content.Length + document.Title.Length;

            if (results.Count == options.TopK)
                break;
        }

        logger?.LogInformation(
            "Hybrid RAG docs={Docs} bm25Hits={Bm25Hits} vectorHits={VectorHits} fused={Fused} selected={Selected} chars={Chars}",
            snapshot.PartsByKey.Count, lexicalKeys.Length, vectorKeys.Length, fused.Count, results.Count, length);

        return new HybridRetrievalBreakdown(
            results,
            lexicalKeys.Take(options.TopK).ToArray(),
            vectorKeys.Take(options.TopK).ToArray(),
            selectedKeys,
            vectorUsed);
    }

    public async Task<bool> AreCurrentAsync(IReadOnlyList<KnowledgeContext> context, CancellationToken cancellationToken)
    {
        var relevant = context.Where(item => item.GameId.HasValue).ToArray();
        var ids = relevant.Select(item => item.GameId!.Value).Distinct().ToArray();
        var games = ids.Length == 0
            ? new Dictionary<Guid, PublicGame>()
            : await KnowledgeCatalog.Project(new KnowledgeCatalog(db).Published().Where(game => ids.Contains(game.Id)))
                .ToDictionaryAsync(game => game.Id, cancellationToken);

        if (!relevant.All(item => games.TryGetValue(item.GameId!.Value, out var game) && item.Version == Version(game)))
            return false;

        var guide = context.FirstOrDefault(item => !item.GameId.HasValue && item.Version is not null);
        return guide is null || guide.Version == (await new KnowledgeCatalog(db).CategoryGuideAsync(cancellationToken)).Content;
    }

    private async Task<KnowledgeSnapshot> GetOrLoadSnapshotAsync(CancellationToken cancellationToken)
    {
        var version = cacheInvalidator.CurrentVersion;
        var cacheKey = $"ai:hybrid:docs:v{version}";
        if (cache.TryGetValue(cacheKey, out KnowledgeSnapshot? cached) && cached is not null)
            return cached;

        var catalog = new KnowledgeCatalog(db);
        var games = await KnowledgeCatalog
            .Project(catalog.Published().OrderBy(game => game.Id).Take(KnowledgeCatalog.MaxChunks))
            .ToListAsync(cancellationToken);
        var categoryGuide = await catalog.CategoryGuideAsync(cancellationToken);
        var gamesById = games.ToDictionary(game => game.Id);

        var documents = games.Select(KnowledgeCatalog.Document)
            .Concat(KnowledgeCatalog.Guides)
            .Append(categoryGuide);

        var parts = documents.SelectMany(KnowledgeCatalog.Split).Take(KnowledgeCatalog.MaxChunks).ToArray();
        var partsByKey = new Dictionary<string, CachedKnowledgePart>(parts.Length, StringComparer.Ordinal);
        var bm25Docs = new List<Bm25Document>(parts.Length);
        var indexedDocs = new List<IndexedDocument>(parts.Length);

        foreach (var part in parts)
        {
            var doc = part.Document;
            var key = BuildPartKey(doc.Type, doc.Id, part.Ordinal);
            PublicGame? game = null;
            if (doc.Type == KnowledgeCatalog.Game)
                gamesById.TryGetValue(doc.Id, out game);

            partsByKey[key] = new CachedKnowledgePart(key, part, game, doc.Id == categoryGuide.Id);
            bm25Docs.Add(new Bm25Document(key, doc.Title, part.Content));
            indexedDocs.Add(new IndexedDocument(key, part.Hash, part.Content));
        }

        var snapshot = new KnowledgeSnapshot(version, categoryGuide.Content, partsByKey, bm25Docs, indexedDocs);
        await HydrateVectorsFromStoreAsync(partsByKey, cancellationToken);
        cache.Set(cacheKey, snapshot, DocumentSnapshotOptions);
        return snapshot;
    }

    private async Task HydrateVectorsFromStoreAsync(
        IReadOnlyDictionary<string, CachedKnowledgePart> partsByKey,
        CancellationToken cancellationToken)
    {
        if (!options.EnableVectorSearch || partsByKey.Count == 0)
            return;

        var identity = options.EmbeddingIdentity;
        var persisted = await db.AiKnowledgeChunks.AsNoTracking()
            .Where(row => row.EmbeddingModel == identity && row.EmbeddingDimensions == options.Dimensions)
            .Take(KnowledgeCatalog.MaxChunks)
            .Select(row => new
            {
                row.SourceType,
                row.SourceId,
                row.Ordinal,
                row.ContentHash,
                row.EmbeddingModel,
                row.EmbeddingData
            })
            .ToListAsync(cancellationToken);

        foreach (var row in persisted)
        {
            // Enforce ordinal model identity comparison (SQL Server may be case-insensitive)
            if (!string.Equals(row.EmbeddingModel, identity, StringComparison.Ordinal))
                continue;

            var key = BuildPartKey(row.SourceType, row.SourceId, row.Ordinal);
            if (!partsByKey.TryGetValue(key, out var entry) ||
                !string.Equals(entry.Part.Hash, row.ContentHash, StringComparison.Ordinal) ||
                !KnowledgeVectors.IsValid(row.EmbeddingData, options.Dimensions))
            {
                continue;
            }

            embeddingIndex.Preload(key, row.ContentHash, KnowledgeVectors.Decode(row.EmbeddingData, options.Dimensions));
        }
    }

    private static IReadOnlyList<Bm25Hit> FilterLexicalHits(string question, IReadOnlyList<Bm25Hit> rawHits)
    {
        if (rawHits.Count == 0)
            return [];

        var queryFoldedTermCount = Bm25Scorer.Tokenize(question)
            .Where(token => !token.StartsWith('~'))
            .Distinct(StringComparer.Ordinal)
            .Count();

        // Filter noisy low-score matches (e.g. matching only a single ultra-common word like "game")
        return rawHits
            .Where(hit =>
            {
                if (hit.Score < MinBm25Score)
                    return false;
                if (queryFoldedTermCount >= 4 && hit.MatchedTerms == 1 && hit.Score < 1.25)
                    return false;
                return true;
            })
            .ToArray();
    }

    public static string BuildPartKey(string sourceType, Guid sourceId, int ordinal) =>
        $"{sourceType}:{sourceId:D}:{ordinal}";

    private static string Version(PublicGame game)
    {
        var document = KnowledgeCatalog.Document(game);
        return document.Title + "\n" + document.Content + "\n" + KnowledgeCatalog.CurrentPrice(game);
    }
}

