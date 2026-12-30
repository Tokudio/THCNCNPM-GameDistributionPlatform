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
    bool VectorSearchUsed,
    RagQueryFilter? AppliedFilter = null,
    string? EmptyFilterAnswer = null,
    IReadOnlyList<StructuredKnowledgeChunk>? SelectedChunks = null,
    bool RerankingApplied = false,
    bool HasConfidentMatch = true);

/// <summary>
/// 2-Stage Hybrid RAG Retrieval Service combining:
/// - Retrieval-level access control &amp; publication enforcement (AccessGroup &amp; Published status before scoring)
/// - Structured Query Processing &amp; Metadata Filtering (DocType, bilingual Categories, VND price bounds, CategoryOverview isolation)
/// - Stage 1 Candidate Generation (CandidateTopK = 20): Okapi BM25 + Versioned Dense Vector Search + RRF Fusion (k = 60)
/// - Stage 2 Reranking: Dedicated IRagReranker narrowing candidates to FinalTopN
/// - Transparent Verified Empty-Catalog Context when a strict genre/price filter has 0 published games
/// </summary>
public sealed class HybridKnowledgeRetrievalService(
    AppDbContext db,
    AiOptions options,
    IMemoryCache cache,
    IAiKnowledgeCacheInvalidator cacheInvalidator,
    InMemoryEmbeddingIndex embeddingIndex,
    ITextEmbeddingProvider? embeddingProvider = null,
    ILogger<HybridKnowledgeRetrievalService>? logger = null,
    IRagReranker? reranker = null) : IKnowledgeRetrievalService
{
    private const int ContextLimit = 4500;
    private const double MinBm25Score = 0.65;
    private readonly IRagReranker activeReranker = reranker ?? new HybridRagReranker();

    private static readonly MemoryCacheEntryOptions DocumentSnapshotOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
    };

    private sealed record CachedKnowledgePart(
        string Key,
        KnowledgePart Part,
        StructuredKnowledgeChunk Structured,
        PublicGame? Game,
        bool IsCategoryGuide);

    private sealed record KnowledgeSnapshot(
        long Version,
        string CategoryGuideContent,
        IReadOnlyList<string> ActiveGameCategoryLabelsVi,
        IReadOnlyList<string> ActiveGameCategoryLabelsEn,
        IReadOnlyDictionary<string, CachedKnowledgePart> PartsByKey,
        IReadOnlyList<CachedKnowledgePart> OrderedParts,
        IReadOnlyList<Bm25Document> Bm25Documents,
        IReadOnlyList<IndexedDocument> IndexedDocuments);

    public async Task<IReadOnlyList<KnowledgeContext>> RetrieveAsync(string question, CancellationToken cancellationToken)
    {
        var breakdown = await EvaluateRetrievalAsync(question, cancellationToken);
        return breakdown.Contexts;
    }

    public Task<HybridRetrievalBreakdown> EvaluateRetrievalAsync(
        string question,
        CancellationToken cancellationToken) =>
        EvaluateRetrievalAsync(
            question,
            new RagRetrievalOptions(
                Mode: options.RetrievalMode,
                UseReranking: options.UseReranking,
                CandidateTopK: options.CandidateTopK,
                FinalTopN: options.TopK,
                AccessGroup: RagAccessGroup.Public,
                IsEnglish: AiIntentClassifier.DetectResponseLanguage(question) == AiLanguage.English),
            cancellationToken);

    public async Task<HybridRetrievalBreakdown> EvaluateRetrievalAsync(
        string question,
        RagRetrievalOptions retrievalOptions,
        CancellationToken cancellationToken)
    {
        KnowledgeSnapshot snapshot;
        using (new AiStageTiming(logger, "hybrid_doc_snapshot"))
            snapshot = await GetOrLoadSnapshotAsync(cancellationToken);

        if (snapshot.PartsByKey.Count == 0)
            return new([], [], [], [], false);

        var finalTopN = retrievalOptions.FinalTopN ?? options.TopK;
        var candidateTopK = Math.Max(retrievalOptions.CandidateTopK, finalTopN);

        // 0. Retrieval-Level Security Gate: strictly enforce AccessGroup and Published status BEFORE scoring
        var authorizedParts = snapshot.OrderedParts
            .Where(entry => IsAuthorizedForRetrieval(entry, retrievalOptions.AccessGroup))
            .ToArray();

        if (authorizedParts.Length == 0)
            return new([], [], [], [], false);

        // Unfiltered BM25 baseline telemetry (used for apples-to-apples Lexical vs Hybrid metrics)
        var baselineBm25Docs = authorizedParts
            .Select(entry => new Bm25Document(entry.Key, entry.Structured.Title, entry.Structured.EmbeddingContent))
            .ToArray();
        var baselineLexicalHits = FilterLexicalHits(question, Bm25Scorer.Score(question, baselineBm25Docs));
        var baselineLexicalTopKeys = baselineLexicalHits.Select(hit => hit.Key).Take(finalTopN).ToArray();

        // 1. Query Analysis & Metadata Filtering
        var isEnglish = retrievalOptions.IsEnglish ||
            AiIntentClassifier.DetectResponseLanguage(question) == AiLanguage.English;
        var filter = RagQueryAnalyzer.Analyze(question, retrievalOptions.AccessGroup);
        var applyMetadataFilter = retrievalOptions.Mode == RagRetrievalMode.HybridWithFilter;

        CachedKnowledgePart[] candidatePool = authorizedParts;
        if (applyMetadataFilter && filter.HasMetadataConstraint)
        {
            candidatePool = ApplyMetadataFilter(authorizedParts, filter);

            // Strict Game genre/price constraint matched 0 published games -> return verified transparent empty outcome
            if (candidatePool.Length == 0 &&
                filter.DocType == RagDocType.Game &&
                (filter.EffectiveCategories.Count > 0 || filter.MinPriceVnd.HasValue || filter.MaxPriceVnd.HasValue))
            {
                var activeLabels = isEnglish ? snapshot.ActiveGameCategoryLabelsEn : snapshot.ActiveGameCategoryLabelsVi;
                var emptyAnswer = BuildVerifiedEmptyFilterMessage(isEnglish, filter, activeLabels);
                var emptyContext = new KnowledgeContext(
                    new ChatSource(isEnglish ? "Store Catalog" : "Danh mục Store", "/store/games", KnowledgeCatalog.Guide),
                    emptyAnswer,
                    null,
                    snapshot.CategoryGuideContent);

                logger?.LogInformation(
                    "Metadata filter matched 0 published games (categories=[{Categories}], minPrice={MinPrice}, maxPrice={MaxPrice}); returning verified empty-catalog context.",
                    string.Join(",", filter.EffectiveCategories), filter.MinPriceVnd, filter.MaxPriceVnd);

                return new HybridRetrievalBreakdown(
                    [emptyContext],
                    baselineLexicalTopKeys,
                    [],
                    [],
                    false,
                    AppliedFilter: filter,
                    EmptyFilterAnswer: emptyAnswer,
                    SelectedChunks: [],
                    RerankingApplied: false,
                    HasConfidentMatch: true);
            }
        }

        var poolByKey = candidatePool.ToDictionary(entry => entry.Key, StringComparer.Ordinal);
        var poolBm25Docs = candidatePool
            .Select(entry => new Bm25Document(entry.Key, entry.Structured.Title, entry.Structured.EmbeddingContent))
            .ToArray();
        var poolIndexedDocs = candidatePool
            .Select(entry => new IndexedDocument(entry.Key, entry.Part.Hash, entry.Structured.EmbeddingContent))
            .ToArray();

        // 2. Stage-1 Retrieval Branches according to RetrievalMode
        IReadOnlyList<Bm25Hit> lexicalHits = [];
        if (retrievalOptions.Mode != RagRetrievalMode.DenseOnly)
        {
            using (new AiStageTiming(logger, "bm25_rank"))
                lexicalHits = FilterLexicalHits(question, Bm25Scorer.Score(question, poolBm25Docs));
        }

        var lexicalKeys = lexicalHits.Select(hit => hit.Key).ToArray();
        var bm25ScoreMap = lexicalHits.ToDictionary(hit => hit.Key, hit => hit.Score, StringComparer.Ordinal);

        IReadOnlyList<VectorHit> vectorHits = [];
        if (retrievalOptions.Mode != RagRetrievalMode.Bm25Only)
        {
            using (new AiStageTiming(logger, "vector_rank"))
                vectorHits = await embeddingIndex.SearchAsync(
                    question, poolIndexedDocs, embeddingProvider, cancellationToken);
        }

        var vectorKeys = vectorHits.Select(hit => hit.Key).ToArray();
        var vectorUsed = vectorKeys.Length > 0;
        var denseScoreMap = vectorHits.ToDictionary(hit => hit.Key, hit => hit.Similarity, StringComparer.Ordinal);

        // 3. Stage-1 Candidate Generation (Top-K = candidateTopK, default 20)
        List<RrfCandidate> stage1Fused;
        using (new AiStageTiming(logger, "rrf_fusion"))
        {
            stage1Fused = retrievalOptions.Mode switch
            {
                RagRetrievalMode.Bm25Only => lexicalKeys
                    .Take(candidateTopK)
                    .Select((key, idx) => new RrfCandidate(key, 1d / (options.RrfK + idx + 1), idx + 1, null))
                    .ToList(),
                RagRetrievalMode.DenseOnly => vectorKeys
                    .Take(candidateTopK)
                    .Select((key, idx) => new RrfCandidate(key, 1d / (options.RrfK + idx + 1), null, idx + 1))
                    .ToList(),
                _ => RrfFusion.Fuse(lexicalKeys, vectorKeys, options.RrfK)
                    .Take(candidateTopK)
                    .ToList()
            };
        }

        // For strict metadata-filtered Game catalog queries (e.g., "game kinh dị gồm những game nào ?",
        // "game dưới 100k", or 429 embedding fallback), guarantee all matching published game primary chunks
        // enter Stage-1 candidates even when price/genre wording has sparse lexical overlap.
        if (applyMetadataFilter &&
            filter.DocType == RagDocType.Game &&
            (filter.EffectiveCategories.Count > 0 || filter.MinPriceVnd.HasValue || filter.MaxPriceVnd.HasValue))
        {
            var present = stage1Fused.Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
            var fallbackBaseScore = 1d / (options.RrfK + candidateTopK + 10);
            foreach (var entry in candidatePool
                .Where(e => e.Part.Ordinal == 0)
                .OrderBy(e => e.Game?.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Key, StringComparer.Ordinal))
            {
                if (stage1Fused.Count >= candidateTopK)
                    break;
                if (present.Add(entry.Key))
                    stage1Fused.Add(new RrfCandidate(entry.Key, fallbackBaseScore, null, null));
            }
        }

        if (stage1Fused.Count == 0)
            return new([], baselineLexicalTopKeys, vectorKeys.Take(finalTopN).ToArray(), [], vectorUsed, filter, null, [], false);

        // 4. Stage-2 Reranking (narrowing Stage-1 CandidateTopK -> FinalTopN)
        IReadOnlyList<string> orderedKeys;
        var rerankingApplied = false;
        if (retrievalOptions.UseReranking)
        {
            using (new AiStageTiming(logger, "stage2_rerank"))
            {
                var rerankCandidates = new List<RagRerankCandidate>(stage1Fused.Count);
                foreach (var candidate in stage1Fused)
                {
                    if (!poolByKey.TryGetValue(candidate.Key, out var entry))
                        continue;

                    rerankCandidates.Add(new RagRerankCandidate(
                        entry.Structured,
                        bm25ScoreMap.GetValueOrDefault(candidate.Key),
                        denseScoreMap.GetValueOrDefault(candidate.Key),
                        candidate.Score,
                        candidate.LexicalRank,
                        candidate.VectorRank));
                }

                var effectiveFilter = applyMetadataFilter ? filter : new RagQueryFilter(MaxAccessGroup: retrievalOptions.AccessGroup);
                var reranked = activeReranker.Rerank(
                    question,
                    effectiveFilter,
                    rerankCandidates,
                    Math.Max(finalTopN * 2, finalTopN));

                orderedKeys = reranked.Select(r => r.Chunk.Metadata.ChunkId).ToArray();
                rerankingApplied = true;
            }
        }
        else
        {
            orderedKeys = stage1Fused.Select(c => c.Key).ToArray();
        }

        // 5. Construct bounded Top-N contexts with live pricing and language-aligned titles/content
        using var constructionTiming = new AiStageTiming(logger, "context_construction");
        var results = new List<KnowledgeContext>(finalTopN);
        var selectedKeys = new List<string>(finalTopN);
        var selectedChunks = new List<StructuredKnowledgeChunk>(finalTopN);
        var length = 0;
        var maxChunksPerUrl = applyMetadataFilter && filter.IsExplicitCatalogListing ? 1 : 2;

        foreach (var key in orderedKeys)
        {
            if (!poolByKey.TryGetValue(key, out var entry))
                continue;

            var part = entry.Part;
            var document = part.Document;
            var sourceTitle = isEnglish && !string.IsNullOrWhiteSpace(document.EnglishTitle)
                ? document.EnglishTitle!
                : document.Title;

            string content;
            if (document.Type == KnowledgeCatalog.Game && entry.Game is not null)
            {
                content = isEnglish
                    ? part.Content + "\n" + KnowledgeCatalog.CurrentPriceEnglish(entry.Game)
                    : part.Content + "\n" + KnowledgeCatalog.CurrentPrice(entry.Game);
            }
            else if (isEnglish && !string.IsNullOrWhiteSpace(document.EnglishContent))
            {
                content = $"{sourceTitle}\n{document.EnglishContent}";
            }
            else
            {
                content = part.Content;
            }

            if (results.Count(item => item.Source.Url == document.Url && item.Source.Title == sourceTitle) >= maxChunksPerUrl ||
                length + content.Length + sourceTitle.Length > ContextLimit)
            {
                continue;
            }

            var version = entry.Game is not null
                ? Version(entry.Game)
                : entry.IsCategoryGuide ? snapshot.CategoryGuideContent : null;

            results.Add(new KnowledgeContext(
                new ChatSource(sourceTitle, document.Url, document.Type),
                content,
                document.Type == KnowledgeCatalog.Game ? entry.Game?.Id : null,
                version));
            selectedKeys.Add(key);
            selectedChunks.Add(entry.Structured);
            length += content.Length + sourceTitle.Length;

            if (results.Count == finalTopN)
                break;
        }

        // Relevance Gate: verify at least one selected chunk has genuine lexical, metadata, or high-confidence dense support
        var isStrictCatalogMatch = applyMetadataFilter &&
            filter.DocType == RagDocType.Game &&
            (filter.EffectiveCategories.Count > 0 || filter.MinPriceVnd.HasValue || filter.MaxPriceVnd.HasValue) &&
            results.Count > 0;
        var hasConfidentMatch = isStrictCatalogMatch ||
            HasConfidentSelection(question, selectedKeys, selectedChunks, bm25ScoreMap, denseScoreMap);

        logger?.LogInformation(
            "Hybrid RAG mode={Mode} rerank={Rerank} lang={Lang} confident={Confident} docs={Docs} pool={Pool} bm25Hits={Bm25Hits} vectorHits={VectorHits} stage1={Stage1} selected={Selected} chars={Chars}",
            retrievalOptions.Mode, rerankingApplied, isEnglish ? "en" : "vi", hasConfidentMatch,
            snapshot.PartsByKey.Count, candidatePool.Length,
            lexicalKeys.Length, vectorKeys.Length, stage1Fused.Count, results.Count, length);

        return new HybridRetrievalBreakdown(
            results,
            baselineLexicalTopKeys,
            vectorKeys.Take(finalTopN).ToArray(),
            selectedKeys,
            vectorUsed,
            AppliedFilter: applyMetadataFilter ? filter : null,
            EmptyFilterAnswer: null,
            SelectedChunks: selectedChunks,
            RerankingApplied: rerankingApplied,
            HasConfidentMatch: hasConfidentMatch);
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

    private static bool IsAuthorizedForRetrieval(CachedKnowledgePart entry, RagAccessGroup callerAccessGroup)
    {
        var meta = entry.Structured.Metadata;
        if (meta.AccessGroup > callerAccessGroup)
            return false;

        if (meta.DocType == RagDocType.Game &&
            !string.Equals(meta.DocumentStatus, "Published", StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    private static CachedKnowledgePart[] ApplyMetadataFilter(
        IReadOnlyList<CachedKnowledgePart> authorizedParts,
        RagQueryFilter filter)
    {
        IEnumerable<CachedKnowledgePart> query = authorizedParts;

        if (filter.ExcludeCategoryOverview)
            query = query.Where(e => e.Structured.Metadata.DocType != RagDocType.CategoryOverview);

        if (filter.DocType.HasValue)
            query = query.Where(e => e.Structured.Metadata.DocType == filter.DocType.Value);

        var filtered = query.ToArray();

        if (filter.EffectiveCategories.Count > 0)
        {
            // Prefer games matching ALL requested categories; if multiple categories requested and intersection is empty,
            // fall back to union (e.g. "hành động bắn súng" when store uses "Action" without a separate "Shooter" tag).
            var intersection = filtered
                .Where(e => filter.EffectiveCategories.All(req =>
                    e.Structured.Metadata.Categories.Contains(req, StringComparer.OrdinalIgnoreCase)))
                .ToArray();

            if (intersection.Length > 0 || filter.EffectiveCategories.Count == 1)
            {
                filtered = intersection;
            }
            else
            {
                filtered = filtered
                    .Where(e => filter.EffectiveCategories.Any(req =>
                        e.Structured.Metadata.Categories.Contains(req, StringComparer.OrdinalIgnoreCase)))
                    .ToArray();
            }
        }

        if (filter.MinPriceVnd.HasValue)
        {
            var min = filter.MinPriceVnd.Value;
            filtered = filtered
                .Where(e => e.Structured.Metadata.PriceVnd.HasValue && e.Structured.Metadata.PriceVnd.Value >= min)
                .ToArray();
        }

        if (filter.MaxPriceVnd.HasValue)
        {
            var max = filter.MaxPriceVnd.Value;
            filtered = filtered
                .Where(e => e.Structured.Metadata.PriceVnd.HasValue && e.Structured.Metadata.PriceVnd.Value <= max)
                .ToArray();
        }

        return filtered;
    }

    private static string BuildVerifiedEmptyFilterMessage(
        bool isEnglish,
        RagQueryFilter filter,
        IReadOnlyList<string> activeCategoryLabels)
    {
        var criteria = new List<string>(2);

        if (filter.EffectiveCategories.Count > 0)
        {
            var genres = string.Join(", ", filter.EffectiveCategories.Select(key =>
                BilingualGenreTaxonomy.GetDisplayLabel(key, isEnglish)));
            criteria.Add(isEnglish ? $"the {genres} category" : $"thể loại {genres}");
        }

        if (filter.MinPriceVnd.HasValue && filter.MaxPriceVnd.HasValue)
        {
            if (filter.MinPriceVnd.Value == 0m && filter.MaxPriceVnd.Value == 0m)
            {
                criteria.Add(isEnglish ? "price 0 VND (Free)" : "miễn phí (0 ₫)");
            }
            else
            {
                var minTxt = AiGameDiscoveryService.FormatMoney(filter.MinPriceVnd.Value, "VND", isEnglish);
                var maxTxt = AiGameDiscoveryService.FormatMoney(filter.MaxPriceVnd.Value, "VND", isEnglish);
                criteria.Add(isEnglish ? $"price range {minTxt}–{maxTxt}" : $"khoảng giá từ {minTxt} đến {maxTxt}");
            }
        }
        else if (filter.MaxPriceVnd.HasValue)
        {
            var maxTxt = AiGameDiscoveryService.FormatMoney(filter.MaxPriceVnd.Value, "VND", isEnglish);
            criteria.Add(isEnglish ? $"price up to {maxTxt}" : $"giá từ {maxTxt} trở xuống");
        }
        else if (filter.MinPriceVnd.HasValue)
        {
            var minTxt = AiGameDiscoveryService.FormatMoney(filter.MinPriceVnd.Value, "VND", isEnglish);
            criteria.Add(isEnglish ? $"price from {minTxt} and up" : $"giá từ {minTxt} trở lên");
        }

        var criteriaText = string.Join(isEnglish ? " with " : " với ", criteria);
        var activeSuggestion = activeCategoryLabels.Count > 0
            ? (isEnglish
                ? $" Available categories with published games on GameVault include: {string.Join(", ", activeCategoryLabels)}."
                : $" Các thể loại hiện đang có trò chơi mở bán trên cửa hàng gồm: {string.Join(", ", activeCategoryLabels)}.")
            : string.Empty;

        return isEnglish
            ? $"Currently, GameVault has no published games in {criteriaText}.{activeSuggestion} You can browse the full Store catalog to explore available titles."
            : $"Hiện cửa hàng GameVault chưa có tựa game nào đang mở bán thuộc {criteriaText}.{activeSuggestion} Bạn có thể xem toàn bộ danh mục tại Cửa hàng để khám phá các trò chơi hiện có.";
    }

    private static bool HasConfidentSelection(
        string question,
        IReadOnlyList<string> selectedKeys,
        IReadOnlyList<StructuredKnowledgeChunk> selectedChunks,
        IReadOnlyDictionary<string, double> bm25ScoreMap,
        IReadOnlyDictionary<string, double> denseScoreMap)
    {
        if (selectedKeys.Count == 0 || selectedChunks.Count == 0)
            return false;

        var informativeTokens = Bm25Scorer.Tokenize(question)
            .Where(token => !token.StartsWith('~') && !HybridRagReranker.IsGenericStoreWord(token))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        for (var i = 0; i < selectedKeys.Count && i < selectedChunks.Count; i++)
        {
            var key = selectedKeys[i];
            var chunk = selectedChunks[i];

            if (denseScoreMap.TryGetValue(key, out var dense) && dense >= 0.50d)
                return true;

            if (bm25ScoreMap.TryGetValue(key, out var bm25) && bm25 >= MinBm25Score)
            {
                if (informativeTokens.Length == 0)
                    return true;

                var chunkText = $"{chunk.Title} {chunk.EnglishTitle} {chunk.EmbeddingContent} {chunk.EnglishContent}";
                var chunkTokens = Bm25Scorer.Tokenize(chunkText)
                    .Where(token => !token.StartsWith('~'))
                    .ToHashSet(StringComparer.Ordinal);
                if (informativeTokens.Any(chunkTokens.Contains))
                    return true;
            }
        }

        return false;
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

        var distinctCategories = games
            .SelectMany(game => game.Categories)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var activeGameCategoryLabelsVi = distinctCategories
            .Select(name => BilingualGenreTaxonomy.FormatBilingualCategoryList([name], 1))
            .Where(label => !string.IsNullOrWhiteSpace(label))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var activeGameCategoryLabelsEn = distinctCategories
            .Select(name => BilingualGenreTaxonomy.FormatEnglishCategoryList([name], 1))
            .Where(label => !string.IsNullOrWhiteSpace(label))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var documents = games.Select(KnowledgeCatalog.Document)
            .Concat(KnowledgeCatalog.Guides)
            .Append(categoryGuide);

        var parts = documents.SelectMany(KnowledgeCatalog.Split).Take(KnowledgeCatalog.MaxChunks).ToArray();
        var partsByKey = new Dictionary<string, CachedKnowledgePart>(parts.Length, StringComparer.Ordinal);
        var orderedParts = new List<CachedKnowledgePart>(parts.Length);
        var bm25Docs = new List<Bm25Document>(parts.Length);
        var indexedDocs = new List<IndexedDocument>(parts.Length);
        var versionTag = $"v{version}";

        foreach (var part in parts)
        {
            var doc = part.Document;
            var key = BuildPartKey(doc.Type, doc.Id, part.Ordinal);
            PublicGame? game = null;
            if (doc.Type == KnowledgeCatalog.Game)
                gamesById.TryGetValue(doc.Id, out game);

            var structured = KnowledgeCatalog.ToStructuredChunk(part, versionTag);
            var cachedPart = new CachedKnowledgePart(key, part, structured, game, doc.Id == categoryGuide.Id);
            partsByKey[key] = cachedPart;
            orderedParts.Add(cachedPart);
            var bm25Title = string.IsNullOrWhiteSpace(doc.EnglishTitle)
                ? doc.Title
                : $"{doc.Title} {doc.EnglishTitle}";
            bm25Docs.Add(new Bm25Document(key, bm25Title, part.Content));
            indexedDocs.Add(new IndexedDocument(key, part.Hash, part.Content));
        }

        var snapshot = new KnowledgeSnapshot(
            version, categoryGuide.Content, activeGameCategoryLabelsVi, activeGameCategoryLabelsEn,
            partsByKey, orderedParts, bm25Docs, indexedDocs);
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

        var expectedVersion = options.CurrentEmbeddingVersion();
        var identity = expectedVersion.EmbeddingModel;
        var persisted = await db.AiKnowledgeChunks.AsNoTracking()
            .Where(row => row.EmbeddingModel == identity && row.EmbeddingDimensions == expectedVersion.Dimension)
            .Take(KnowledgeCatalog.MaxChunks)
            .Select(row => new
            {
                row.SourceType,
                row.SourceId,
                row.Ordinal,
                row.ContentHash,
                row.EmbeddingModel,
                row.EmbeddingData,
                row.UpdatedAtUtc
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
                !KnowledgeVectors.IsValid(row.EmbeddingData, expectedVersion.Dimension))
            {
                continue;
            }

            var rowVersion = expectedVersion with { EmbeddedAtUtc = row.UpdatedAtUtc };
            embeddingIndex.Preload(
                key,
                row.ContentHash,
                KnowledgeVectors.Decode(row.EmbeddingData, expectedVersion.Dimension),
                rowVersion);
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
