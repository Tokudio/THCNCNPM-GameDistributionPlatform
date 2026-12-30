using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

/// <summary>
/// Stage-2 deterministic reranker scoring (Query, CandidateChunk) pairs from Stage-1 Hybrid retrieval.
/// Combines Stage-1 RRF consensus, dense semantic similarity, query token coverage, exact phrase/bigram
/// matching, HeadingPath/Title overlap, structured metadata alignment, and adaptive noise pruning.
/// Runs locally in pure C# (&lt;1 ms) with zero extra LLM calls and deterministic cross-OS tie-breaking.
/// </summary>
public sealed class HybridRagReranker : IRagReranker
{
    private static readonly HashSet<string> GenericStoreWords = new(StringComparer.Ordinal)
    {
        "game", "games", "tro", "choi", "tua", "store", "gamevault", "cua", "hang", "mo", "xem"
    };

    internal static bool IsGenericStoreWord(string foldedToken) => GenericStoreWords.Contains(foldedToken);

    public IReadOnlyList<RagRerankResult> Rerank(
        string query,
        RagQueryFilter filter,
        IReadOnlyList<RagRerankCandidate> candidates,
        int topN)
    {
        if (candidates.Count == 0 || topN <= 0)
            return [];

        var foldedQuery = AiIntentClassifier.FoldVietnamese(query);
        var queryTokens = Bm25Scorer.Tokenize(query)
            .Where(token => !token.StartsWith('~'))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var informativeTokens = queryTokens
            .Where(token => !GenericStoreWords.Contains(token))
            .ToArray();
        if (informativeTokens.Length == 0)
            informativeTokens = queryTokens;

        var queryBigrams = BuildBigrams(informativeTokens);

        var maxRrf = candidates.Max(c => c.RrfScore);
        if (maxRrf <= 0d) maxRrf = 1d;

        var maxBm25 = candidates.Max(c => c.Bm25Score);
        var hasDenseSignals = candidates.Any(c => c.DenseScore > 0d);
        var isPolicyQuery = !filter.HasMetadataConstraint && RagQueryAnalyzer.IsPolicyOrGuideQuery(query);
        var isCategoryOverviewQuery = RagQueryAnalyzer.IsCategoryOverviewQuestion(query);
        var isStrictCatalogFilter =
            filter.DocType == RagDocType.Game &&
            (filter.EffectiveCategories.Count > 0 || filter.MinPriceVnd.HasValue || filter.MaxPriceVnd.HasValue);

        var scored = new List<(RagRerankResult Result, int InformativeMatches, double DenseScore, double Bm25Norm)>(candidates.Count);

        foreach (var candidate in candidates)
        {
            var chunk = candidate.Chunk;
            var meta = chunk.Metadata;

            // 1. Normalized Stage-1 RRF consensus (0..1)
            var rrfNorm = candidate.RrfScore / maxRrf;
            var denseNorm = Math.Clamp(candidate.DenseScore, 0d, 1d);
            var bm25Norm = maxBm25 > 0d ? Math.Clamp(candidate.Bm25Score / maxBm25, 0d, 1d) : 0d;

            // 2. Informative token coverage across Title + EnglishTitle + HeadingPath + Content
            var foldedTitle = AiIntentClassifier.FoldVietnamese(chunk.Title);
            var foldedEnglishTitle = AiIntentClassifier.FoldVietnamese(chunk.EnglishTitle ?? string.Empty);
            var foldedHeading = AiIntentClassifier.FoldVietnamese(meta.HeadingPath);
            var foldedBody = AiIntentClassifier.FoldVietnamese(chunk.EmbeddingContent + " " + (chunk.EnglishContent ?? string.Empty));

            var chunkTokens = Bm25Scorer.Tokenize($"{chunk.Title} {chunk.EnglishTitle} {meta.HeadingPath} {chunk.EmbeddingContent} {chunk.EnglishContent}")
                .Where(token => !token.StartsWith('~'))
                .ToHashSet(StringComparer.Ordinal);
            var titleTokens = Bm25Scorer.Tokenize($"{chunk.Title} {chunk.EnglishTitle} {meta.HeadingPath}")
                .Where(token => !token.StartsWith('~'))
                .ToHashSet(StringComparer.Ordinal);

            var informativeMatches = informativeTokens.Count(chunkTokens.Contains);
            double tokenCoverage = informativeTokens.Length > 0
                ? (double)informativeMatches / informativeTokens.Length
                : 0d;
            double titleCoverage = informativeTokens.Length > 0
                ? (double)informativeTokens.Count(titleTokens.Contains) / informativeTokens.Length
                : 0d;

            // Exact game/guide title match inside query gives a strong precision boost
            double exactTitleBoost = 0d;
            if ((foldedTitle.Length >= 3 && AiContextResolver.ContainsWholePhrase(foldedQuery, foldedTitle)) ||
                (foldedEnglishTitle.Length >= 3 && AiContextResolver.ContainsWholePhrase(foldedQuery, foldedEnglishTitle)))
                exactTitleBoost = 0.30d;
            else if (foldedHeading.Length >= 3 && AiContextResolver.ContainsWholePhrase(foldedQuery, foldedHeading))
                exactTitleBoost = 0.16d;

            // 3. Consecutive informative phrase / bigram overlap
            double phraseScore = 0d;
            if (queryBigrams.Count > 0)
            {
                var matchedBigrams = queryBigrams.Count(bg =>
                    foldedTitle.Contains(bg, StringComparison.Ordinal) ||
                    foldedBody.Contains(bg, StringComparison.Ordinal));
                phraseScore = (double)matchedBigrams / queryBigrams.Count;
            }

            // 4. Structured metadata alignment
            double metadataBoost = 0d;

            if (filter.EffectiveCategories.Count > 0)
            {
                var catMatches = filter.EffectiveCategories.Count(req =>
                    meta.Categories.Contains(req, StringComparer.OrdinalIgnoreCase));
                metadataBoost += 0.24d * ((double)catMatches / filter.EffectiveCategories.Count);
            }

            if (filter.MinPriceVnd.HasValue || filter.MaxPriceVnd.HasValue)
            {
                if (meta.PriceVnd.HasValue)
                {
                    var withinMin = !filter.MinPriceVnd.HasValue || meta.PriceVnd.Value >= filter.MinPriceVnd.Value;
                    var withinMax = !filter.MaxPriceVnd.HasValue || meta.PriceVnd.Value <= filter.MaxPriceVnd.Value;
                    metadataBoost += (withinMin && withinMax) ? 0.14d : -0.45d;
                }
            }

            if (filter.DocType.HasValue)
            {
                metadataBoost += meta.DocType == filter.DocType.Value ? 0.14d : -0.40d;
            }
            else if (isPolicyQuery)
            {
                if (meta.DocType is RagDocType.Policy or RagDocType.StoreGuide)
                    metadataBoost += 0.12d;
                else if (meta.DocType == RagDocType.Game)
                    metadataBoost -= 0.06d;
            }

            if (meta.DocType == RagDocType.CategoryOverview && !isCategoryOverviewQuery)
                metadataBoost -= 0.40d;

            // Slight preference for primary chunk (Ordinal == 0) when scores tie
            var primaryChunkBonus = chunk.Ordinal == 0 ? 0.01d : 0d;

            // Balanced fusion between Stage-1 RRF, Dense semantic similarity, informative token coverage & metadata
            var finalScore = hasDenseSignals
                ? (0.30d * rrfNorm) +
                  (0.28d * denseNorm) +
                  (0.14d * tokenCoverage) +
                  (0.10d * titleCoverage) +
                  (0.08d * phraseScore) +
                  (0.06d * bm25Norm) +
                  exactTitleBoost +
                  metadataBoost +
                  primaryChunkBonus
                : (0.40d * rrfNorm) +
                  (0.22d * tokenCoverage) +
                  (0.14d * titleCoverage) +
                  (0.12d * phraseScore) +
                  (0.08d * bm25Norm) +
                  exactTitleBoost +
                  metadataBoost +
                  primaryChunkBonus;

            scored.Add((
                new RagRerankResult(chunk, finalScore, candidate.RrfScore, candidate.LexicalRank, candidate.VectorRank),
                informativeMatches,
                denseNorm,
                bm25Norm));
        }

        var ordered = scored
            .OrderByDescending(item => Math.Round(item.Result.RerankScore, 10))
            .ThenByDescending(item => Math.Round(item.Result.BaseRrfScore, 12))
            .ThenBy(item => item.Result.VectorRank ?? int.MaxValue)
            .ThenBy(item => item.Result.LexicalRank ?? int.MaxValue)
            .ThenBy(item => item.Result.Chunk.Metadata.ChunkId, StringComparer.Ordinal)
            .ToArray();

        if (ordered.Length == 0)
            return [];

        // Stage-2 Adaptive Precision Pruning:
        // For strict metadata-filtered catalog queries (e.g. "game kinh dị gồm những game nào ?"), keep ALL matching games up to topN.
        // For open-ended semantic/exact queries, prune weak lexical-only background noise that has zero semantic support
        // and falls well below the top ranked hit (significantly improves Precision@K while preserving Recall@K).
        var topScore = ordered[0].Result.RerankScore;
        var pruned = new List<RagRerankResult>(Math.Min(topN, ordered.Length));

        for (var i = 0; i < ordered.Length && pruned.Count < topN; i++)
        {
            var item = ordered[i];
            if (i == 0 || isStrictCatalogFilter)
            {
                pruned.Add(item.Result);
                continue;
            }

            // Drop background noise chunks that neither matched dense vectors nor matched >=2 informative tokens/strong BM25
            if (hasDenseSignals && item.DenseScore <= 0d && item.InformativeMatches < 2 && item.Bm25Norm < 0.60d)
                continue;

            // Drop tail items far below the top candidate
            if (item.Result.RerankScore < topScore * 0.48d)
                continue;

            pruned.Add(item.Result);
        }

        return pruned;
    }

    private static List<string> BuildBigrams(IReadOnlyList<string> tokens)
    {
        if (tokens.Count < 2)
            return [];

        var bigrams = new List<string>(tokens.Count - 1);
        for (var i = 0; i < tokens.Count - 1; i++)
            bigrams.Add(tokens[i] + " " + tokens[i + 1]);
        return bigrams;
    }
}
