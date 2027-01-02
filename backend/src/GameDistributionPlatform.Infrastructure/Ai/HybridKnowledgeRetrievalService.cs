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
    bool HasConfidentMatch = true,
    int? TotalMatchedGamesCount = null);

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

        // 1a. Strict Anti-Hallucination Guard for unsupported hardware/physical discs & nonexistent external game titles
        // (active when AllowLiveStoreSnapshot is enabled on live RagChatService calls; never alters RagEvaluation ablation)
        if (retrievalOptions.AllowLiveStoreSnapshot &&
            RagQueryAnalyzer.HasNonStoreHardwareOrSpecificExternalTitle(question))
        {
            var (_, foldedQuery) = AiIntentClassifier.NormalizeForIntent(question);
            var matchedPublishedTitle = authorizedParts.Any(entry =>
                entry.Game is not null &&
                AiContextResolver.ContainsWholePhrase(foldedQuery, AiIntentClassifier.FoldVietnamese(entry.Game.Title)));

            if (!matchedPublishedTitle)
            {
                var hardwareAnswer = RagQueryAnalyzer.IsUnsupportedHardwareQuery(question)
                    ? (isEnglish
                        ? "GameVault is a digital PC game distribution platform (direct .zip downloads) and does not sell gaming consoles, hardware, or physical discs."
                        : "Hiện tại GameVault là nền tảng phân phối trò chơi kỹ thuật số (tải trực tiếp gói .zip trên PC) và không kinh doanh máy chơi game, phần cứng hay đĩa vật lý.")
                    : null;

                return new HybridRetrievalBreakdown(
                    [],
                    baselineLexicalTopKeys,
                    [],
                    [],
                    false,
                    AppliedFilter: filter,
                    EmptyFilterAnswer: hardwareAnswer,
                    SelectedChunks: [],
                    RerankingApplied: false,
                    HasConfidentMatch: false);
            }
        }

        // 1b. Dual-Track Multi-Intent Retrieval (Game Discovery/Filter + Policy/Guide in one query)
        if (applyMetadataFilter && filter.IsMixedGameAndPolicyQuery)
        {
            return await EvaluateDualTrackAsync(
                question, snapshot, authorizedParts, baselineLexicalTopKeys,
                filter, retrievalOptions, isEnglish, candidateTopK, cancellationToken);
        }

        CachedKnowledgePart[] candidatePool = authorizedParts;
        int? totalMatchedGamesCount = null;
        if (applyMetadataFilter && filter.HasMetadataConstraint)
        {
            candidatePool = ApplyMetadataFilter(authorizedParts, filter);

            if (filter.DocType == RagDocType.Game &&
                (filter.EffectiveCategories.Count > 0 || filter.MinPriceVnd.HasValue || filter.MaxPriceVnd.HasValue))
            {
                totalMatchedGamesCount = candidatePool
                    .Where(entry => entry.Game is not null)
                    .Select(entry => entry.Game!.Id)
                    .Distinct()
                    .Count();
            }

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
                    HasConfidentMatch: true,
                    TotalMatchedGamesCount: 0);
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
                version,
                document.Type == KnowledgeCatalog.Game ? totalMatchedGamesCount : null));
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

        // Verified Live Store Snapshot Grounding for open-ended in-domain GameVault queries
        // (strictly guarded: NEVER attaches for external/nonexistent game titles, hardware/consoles, or RagEvaluation ablation)
        var hasAnyGameContext = results.Any(item => item.GameId.HasValue);
        if (retrievalOptions.AllowLiveStoreSnapshot &&
            RagQueryAnalyzer.IsOpenInDomainStoreQuery(question) &&
            !RagQueryAnalyzer.HasNonStoreHardwareOrSpecificExternalTitle(question) &&
            (results.Count < 2 || !hasConfidentMatch || !hasAnyGameContext || RagQueryAnalyzer.IsBroadStoreOverviewQuery(question)))
        {
            AppendLiveStoreSnapshotGrounding(
                question, snapshot, authorizedParts, isEnglish,
                results, selectedKeys, selectedChunks, ref length);
            if (results.Count > 0)
                hasConfidentMatch = true;
        }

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
            HasConfidentMatch: hasConfidentMatch,
            TotalMatchedGamesCount: totalMatchedGamesCount);
    }

    private async Task<HybridRetrievalBreakdown> EvaluateDualTrackAsync(
        string question,
        KnowledgeSnapshot snapshot,
        CachedKnowledgePart[] authorizedParts,
        string[] baselineLexicalTopKeys,
        RagQueryFilter filter,
        RagRetrievalOptions retrievalOptions,
        bool isEnglish,
        int candidateTopK,
        CancellationToken cancellationToken)
    {
        // Dedicated per-track character budgets ensure neither Game nor Policy track starves the other.
        const int gameBudgetChars = 2400;
        const int policyBudgetChars = 2400;
        const int maxGames = 4;
        const int maxPolicies = 3;

        var results = new List<KnowledgeContext>(maxGames + maxPolicies);
        var selectedKeys = new List<string>(maxGames + maxPolicies);
        var selectedChunks = new List<StructuredKnowledgeChunk>(maxGames + maxPolicies);
        var vectorUsed = false;
        var trackAConfident = false;
        var trackBConfident = false;
        var vectorKeysCollected = new List<string>();

        // --- Track A: Game Track (with strict Metadata Filtering if genre/price present) ---
        var gameFilter = filter with { DocType = RagDocType.Game, ExcludeCategoryOverview = true };
        var gamePool = ApplyMetadataFilter(authorizedParts, gameFilter);
        var hasStrictGameConstraint =
            gameFilter.EffectiveCategories.Count > 0 ||
            gameFilter.MinPriceVnd.HasValue ||
            gameFilter.MaxPriceVnd.HasValue;
        int? totalMatchedGamesCount = hasStrictGameConstraint
            ? gamePool.Where(e => e.Game is not null).Select(e => e.Game!.Id).Distinct().Count()
            : null;

        if (gamePool.Length == 0 && hasStrictGameConstraint)
        {
            var activeLabels = isEnglish ? snapshot.ActiveGameCategoryLabelsEn : snapshot.ActiveGameCategoryLabelsVi;
            var emptyAnswer = BuildVerifiedEmptyFilterMessage(isEnglish, gameFilter, activeLabels);
            results.Add(new KnowledgeContext(
                new ChatSource(isEnglish ? "Store Catalog" : "Danh mục Store", "/store/games", KnowledgeCatalog.Guide),
                emptyAnswer,
                null,
                null));
            trackAConfident = true;
        }
        else if (gamePool.Length > 0)
        {
            var trackA = await RunTrackAsync(
                question, gamePool, gameFilter, retrievalOptions, isEnglish,
                candidateTopK, maxGames, gameBudgetChars,
                ensureAllPrimaryGames: hasStrictGameConstraint,
                maxChunksPerUrl: 1,
                snapshot.CategoryGuideContent,
                totalMatchedGamesCount,
                cancellationToken);
            vectorUsed |= trackA.VectorUsed;
            vectorKeysCollected.AddRange(trackA.VectorKeys);
            results.AddRange(trackA.Contexts);
            selectedKeys.AddRange(trackA.SelectedKeys);
            selectedChunks.AddRange(trackA.SelectedChunks);
            trackAConfident = trackA.HasConfidentMatch || (hasStrictGameConstraint && trackA.Contexts.Count > 0);
        }

        // --- Track B: Policy & StoreGuide Track (isolated from Game filter) ---
        var policyPool = authorizedParts
            .Where(e => e.Structured.Metadata.DocType is RagDocType.Policy or RagDocType.StoreGuide)
            .ToArray();
        if (policyPool.Length > 0)
        {
            var policyFilter = new RagQueryFilter(
                ExcludeCategoryOverview: true,
                MaxAccessGroup: retrievalOptions.AccessGroup);
            var trackB = await RunTrackAsync(
                question, policyPool, policyFilter, retrievalOptions, isEnglish,
                candidateTopK, maxPolicies, policyBudgetChars,
                ensureAllPrimaryGames: false,
                maxChunksPerUrl: 1,
                snapshot.CategoryGuideContent,
                null,
                cancellationToken);
            vectorUsed |= trackB.VectorUsed;
            vectorKeysCollected.AddRange(trackB.VectorKeys);
            results.AddRange(trackB.Contexts);
            selectedKeys.AddRange(trackB.SelectedKeys);
            selectedChunks.AddRange(trackB.SelectedChunks);
            trackBConfident = trackB.HasConfidentMatch;
        }

        var hasConfident = results.Count > 0 && (trackAConfident || trackBConfident);

        logger?.LogInformation(
            "Dual-Track Hybrid RAG lang={Lang} confident={Confident} games={Games} guides={Guides} total={Total}",
            isEnglish ? "en" : "vi", hasConfident,
            results.Count(c => c.GameId.HasValue),
            results.Count(c => !c.GameId.HasValue),
            results.Count);

        return new HybridRetrievalBreakdown(
            results,
            baselineLexicalTopKeys,
            vectorKeysCollected.Take(maxGames + maxPolicies).ToArray(),
            selectedKeys,
            vectorUsed,
            AppliedFilter: filter,
            EmptyFilterAnswer: null,
            SelectedChunks: selectedChunks,
            RerankingApplied: retrievalOptions.UseReranking,
            HasConfidentMatch: hasConfident,
            TotalMatchedGamesCount: totalMatchedGamesCount);
    }

    private sealed record TrackRetrievalOutput(
        IReadOnlyList<KnowledgeContext> Contexts,
        IReadOnlyList<string> SelectedKeys,
        IReadOnlyList<StructuredKnowledgeChunk> SelectedChunks,
        IReadOnlyList<string> VectorKeys,
        bool VectorUsed,
        bool HasConfidentMatch);

    private async Task<TrackRetrievalOutput> RunTrackAsync(
        string question,
        CachedKnowledgePart[] pool,
        RagQueryFilter trackFilter,
        RagRetrievalOptions retrievalOptions,
        bool isEnglish,
        int candidateTopK,
        int maxItems,
        int charBudget,
        bool ensureAllPrimaryGames,
        int maxChunksPerUrl,
        string categoryGuideContent,
        int? totalMatchedGamesCount,
        CancellationToken cancellationToken)
    {
        var poolByKey = pool.ToDictionary(entry => entry.Key, StringComparer.Ordinal);
        var poolBm25Docs = pool
            .Select(entry => new Bm25Document(entry.Key, entry.Structured.Title, entry.Structured.EmbeddingContent))
            .ToArray();
        var poolIndexedDocs = pool
            .Select(entry => new IndexedDocument(entry.Key, entry.Part.Hash, entry.Structured.EmbeddingContent))
            .ToArray();

        IReadOnlyList<Bm25Hit> lexicalHits = retrievalOptions.Mode != RagRetrievalMode.DenseOnly
            ? FilterLexicalHits(question, Bm25Scorer.Score(question, poolBm25Docs))
            : [];
        var lexicalKeys = lexicalHits.Select(h => h.Key).ToArray();
        var bm25ScoreMap = lexicalHits.ToDictionary(h => h.Key, h => h.Score, StringComparer.Ordinal);

        IReadOnlyList<VectorHit> vectorHits = retrievalOptions.Mode != RagRetrievalMode.Bm25Only
            ? await embeddingIndex.SearchAsync(question, poolIndexedDocs, embeddingProvider, cancellationToken)
            : [];
        var vectorKeys = vectorHits.Select(h => h.Key).ToArray();
        var vectorUsed = vectorKeys.Length > 0;
        var denseScoreMap = vectorHits.ToDictionary(h => h.Key, h => h.Similarity, StringComparer.Ordinal);

        var stage1 = retrievalOptions.Mode switch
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

        if (ensureAllPrimaryGames)
        {
            var present = stage1.Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
            var fallbackBase = 1d / (options.RrfK + candidateTopK + 10);
            foreach (var entry in pool
                .Where(e => e.Part.Ordinal == 0)
                .OrderBy(e => e.Game?.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Key, StringComparer.Ordinal))
            {
                if (stage1.Count >= candidateTopK)
                    break;
                if (present.Add(entry.Key))
                    stage1.Add(new RrfCandidate(entry.Key, fallbackBase, null, null));
            }
        }

        if (stage1.Count == 0)
            return new([], [], [], vectorKeys, vectorUsed, false);

        IReadOnlyList<string> orderedKeys;
        if (retrievalOptions.UseReranking)
        {
            var rerankCandidates = new List<RagRerankCandidate>(stage1.Count);
            foreach (var candidate in stage1)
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

            var reranked = activeReranker.Rerank(question, trackFilter, rerankCandidates, Math.Max(maxItems * 2, maxItems));
            orderedKeys = reranked.Select(r => r.Chunk.Metadata.ChunkId).ToArray();
        }
        else
        {
            orderedKeys = stage1.Select(c => c.Key).ToArray();
        }

        var contexts = new List<KnowledgeContext>(maxItems);
        var selectedKeys = new List<string>(maxItems);
        var selectedChunks = new List<StructuredKnowledgeChunk>(maxItems);
        var usedChars = 0;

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

            if (contexts.Count(item => item.Source.Url == document.Url && item.Source.Title == sourceTitle) >= maxChunksPerUrl ||
                usedChars + content.Length + sourceTitle.Length > charBudget)
            {
                continue;
            }

            var version = entry.Game is not null
                ? Version(entry.Game)
                : entry.IsCategoryGuide ? categoryGuideContent : null;

            contexts.Add(new KnowledgeContext(
                new ChatSource(sourceTitle, document.Url, document.Type),
                content,
                document.Type == KnowledgeCatalog.Game ? entry.Game?.Id : null,
                version,
                document.Type == KnowledgeCatalog.Game ? totalMatchedGamesCount : null));
            selectedKeys.Add(key);
            selectedChunks.Add(entry.Structured);
            usedChars += content.Length + sourceTitle.Length;

            if (contexts.Count == maxItems)
                break;
        }

        var hasConfident = contexts.Count > 0 &&
            (ensureAllPrimaryGames || HasConfidentSelection(question, selectedKeys, selectedChunks, bm25ScoreMap, denseScoreMap));

        return new TrackRetrievalOutput(contexts, selectedKeys, selectedChunks, vectorKeys, vectorUsed, hasConfident);
    }

    private static void AppendLiveStoreSnapshotGrounding(
        string question,
        KnowledgeSnapshot snapshot,
        CachedKnowledgePart[] authorizedParts,
        bool isEnglish,
        List<KnowledgeContext> results,
        List<string> selectedKeys,
        List<StructuredKnowledgeChunk> selectedChunks,
        ref int length)
    {
        var primaryGames = authorizedParts
            .Where(e => e.Part.Ordinal == 0 && e.Game is not null)
            .ToArray();

        if (primaryGames.Length == 0)
            return;

        var (_, folded) = AiIntentClassifier.NormalizeForIntent(question);
        var preferBudget = folded.Contains("gia re", StringComparison.Ordinal) ||
            folded.Contains("cheap", StringComparison.Ordinal) ||
            folded.Contains("budget", StringComparison.Ordinal) ||
            folded.Contains("mien phi", StringComparison.Ordinal) ||
            folded.Contains("free", StringComparison.Ordinal);

        var rankedGames = primaryGames
            .Select(entry => (
                Entry: entry,
                FinalPrice: GameDistributionPlatform.Application.Orders.OrderPricing.Total(
                    entry.Game!.Price, entry.Game.DiscountPercent)))
            .OrderBy(item => preferBudget ? item.FinalPrice : (item.FinalPrice == 0m ? 0m : item.Entry.Game!.DiscountPercent > 0 ? 1m : 2m))
            .ThenBy(item => item.FinalPrice)
            .ThenBy(item => item.Entry.Game!.Title, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var isBroadOverview = RagQueryAnalyzer.IsBroadStoreOverviewQuery(question);
        var hasAnyGame = results.Any(item => item.GameId.HasValue);

        // When an open game recommendation query only matched generic policy/guide chunks (0 games),
        // prune unrelated guides so live Published games and the Verified Store Snapshot fit cleanly.
        if (!hasAnyGame)
        {
            var maxKeptGuides = isBroadOverview ? 2 : 0;
            if (results.Count > maxKeptGuides)
            {
                results.RemoveRange(maxKeptGuides, results.Count - maxKeptGuides);
                if (selectedKeys.Count > maxKeptGuides)
                    selectedKeys.RemoveRange(maxKeptGuides, selectedKeys.Count - maxKeptGuides);
                if (selectedChunks.Count > maxKeptGuides)
                    selectedChunks.RemoveRange(maxKeptGuides, selectedChunks.Count - maxKeptGuides);
                length = results.Sum(item => item.Content.Length + item.Source.Title.Length);
            }
        }

        // If retrieval returned 0 games for an open recommendation query (e.g., unaccented/colloquial),
        // add up to 3 top matching published game contexts with verified live pricing and routes.
        if (!results.Any(item => item.GameId.HasValue))
        {
            foreach (var (entry, _) in rankedGames.Take(3))
            {
                var doc = entry.Part.Document;
                var content = isEnglish
                    ? entry.Part.Content + "\n" + KnowledgeCatalog.CurrentPriceEnglish(entry.Game!)
                    : entry.Part.Content + "\n" + KnowledgeCatalog.CurrentPrice(entry.Game!);
                if (length + content.Length + doc.Title.Length > ContextLimit)
                    break;

                results.Add(new KnowledgeContext(
                    new ChatSource(doc.Title, doc.Url, doc.Type),
                    content,
                    entry.Game!.Id,
                    Version(entry.Game)));
                selectedKeys.Add(entry.Key);
                selectedChunks.Add(entry.Structured);
                length += content.Length + doc.Title.Length;
            }
        }

        // Build concise Verified Live Store Snapshot (Version = null so AreCurrentAsync never compares it to CategoryGuide)
        var freeCount = rankedGames.Count(x => x.FinalPrice == 0m);
        var paidCount = rankedGames.Length - freeCount;
        var categoryCounts = primaryGames
            .SelectMany(e => e.Game!.Categories.Distinct(StringComparer.OrdinalIgnoreCase))
            .GroupBy(cat => cat, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .Select(g =>
            {
                var label = isEnglish
                    ? BilingualGenreTaxonomy.FormatEnglishCategoryList([g.Key], 1)
                    : BilingualGenreTaxonomy.FormatBilingualCategoryList([g.Key], 1);
                return $"{label} ({g.Count()})";
            })
            .ToArray();

        var highlights = rankedGames
            .Take(6)
            .Select(item =>
            {
                var g = item.Entry.Game!;
                var priceTxt = item.FinalPrice == 0m
                    ? (isEnglish ? "Free (0 VND)" : "Miễn phí (0 ₫)")
                    : AiGameDiscoveryService.FormatMoney(item.FinalPrice, g.Currency, isEnglish);
                var catTxt = g.Categories.Length > 0
                    ? (isEnglish
                        ? BilingualGenreTaxonomy.FormatEnglishCategoryList(g.Categories, 2)
                        : BilingualGenreTaxonomy.FormatBilingualCategoryList(g.Categories, 2))
                    : string.Empty;
                return string.IsNullOrWhiteSpace(catTxt)
                    ? $"{g.Title} ({priceTxt})"
                    : $"{g.Title} ({catTxt}, {priceTxt})";
            })
            .ToArray();

        var snapshotText = isEnglish
            ? $"Live GameVault Store Snapshot: {rankedGames.Length} published game(s) ({freeCount} free, {paidCount} paid). Active categories: {string.Join(", ", categoryCounts)}. Highlighted titles: {string.Join("; ", highlights)}. Key features: browse & filter by final discounted price (/store/games), buy via VNPay / My Wallet (automatic VNPay or manual top-up at /wallet) / Mock Payment or claim free games, download .zip installers directly in My Library (/library) with no license key, request refunds within 2 days at /orders, save Wishlist (/wishlist), rate 1–5 stars, or chat live with Admin (/support)."
            : $"Tổng quan trực tiếp cửa hàng GameVault: hiện có {rankedGames.Length} trò chơi đang mở bán ({freeCount} miễn phí, {paidCount} trả phí). Các thể loại hiện có: {string.Join(", ", categoryCounts)}. Một số tựa game tiêu biểu: {string.Join("; ", highlights)}. Tính năng chính: lọc theo thể loại và giá sau giảm (/store/games), mua qua VNPay / Ví của tôi (nạp VNPay tự động hoặc thủ công tại /wallet) / Thanh toán mô phỏng hoặc nhận game miễn phí 0 ₫, tải trực tiếp gói .zip tại Thư viện (/library) không cần License Key, hoàn tiền trong 2 ngày tại Lịch sử đơn hàng (/orders), lưu Wishlist (/wishlist), đánh giá 1–5 sao và chat hỗ trợ trực tiếp với Admin (/support).";

        var snapshotTitle = isEnglish ? "Store Catalog" : "Danh mục Store";
        if (length + snapshotText.Length + snapshotTitle.Length <= ContextLimit + 1200)
        {
            results.Add(new KnowledgeContext(
                new ChatSource(snapshotTitle, "/store/games", KnowledgeCatalog.Guide),
                snapshotText,
                null,
                null));
            length += snapshotText.Length + snapshotTitle.Length;
        }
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
        var categoryGuide = await catalog.CategoryGuideAsync(cancellationToken);

        // Always load ALL static Guides + CategoryGuide FIRST so large catalogs (1,000+ games)
        // never push platform guides/policies out of the snapshot chunk budget.
        var guideParts = KnowledgeCatalog.Guides
            .Append(categoryGuide)
            .SelectMany(KnowledgeCatalog.Split)
            .ToArray();

        var remainingChunkBudget = Math.Max(0, options.MaxIndexedChunks - guideParts.Length);
        var games = await KnowledgeCatalog
            .Project(catalog.Published().OrderBy(game => game.Id).Take(options.MaxCatalogScanGames))
            .ToListAsync(cancellationToken);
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

        var gameParts = games
            .Select(KnowledgeCatalog.Document)
            .SelectMany(KnowledgeCatalog.Split)
            .Take(remainingChunkBudget)
            .ToArray();

        var parts = guideParts.Concat(gameParts).ToArray();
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
        var storageIdentity = options.EmbeddingStorageIdentity;
        var persisted = await db.AiKnowledgeChunks.AsNoTracking()
            .Where(row => row.EmbeddingModel == storageIdentity && row.EmbeddingDimensions == expectedVersion.Dimension)
            .Take(options.MaxIndexedChunks)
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
            // Enforce strict ordinal match on "{Provider}:{Model}@{Version}" (rejects legacy unversioned or stale versions)
            if (!string.Equals(row.EmbeddingModel, storageIdentity, StringComparison.Ordinal))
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
