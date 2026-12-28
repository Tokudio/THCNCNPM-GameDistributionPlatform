namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed record RrfCandidate(string Key, double Score, int? LexicalRank, int? VectorRank);

/// <summary>
/// Reciprocal Rank Fusion (RRF): RrfScore(d) = 1 / (k + rank_BM25(d)) + 1 / (k + rank_Vector(d)).
/// Documents appearing in both branches naturally receive higher fused scores than single-branch hits.
/// </summary>
public static class RrfFusion
{
    public const int DefaultK = 60;
    private const int ScorePrecisionDigits = 12;

    public static IReadOnlyList<RrfCandidate> Fuse(
        IReadOnlyList<string> lexicalRankedKeys,
        IReadOnlyList<string> vectorRankedKeys,
        int k = DefaultK)
    {
        if (k < 1)
            throw new ArgumentOutOfRangeException(nameof(k), "RRF constant k must be >= 1.");

        var entries = new Dictionary<string, (double Score, int? LexicalRank, int? VectorRank)>(StringComparer.Ordinal);

        for (var i = 0; i < lexicalRankedKeys.Count; i++)
        {
            var key = lexicalRankedKeys[i];
            if (entries.TryGetValue(key, out var existing) && existing.LexicalRank.HasValue)
                continue;

            var rank = i + 1;
            var contrib = 1d / (k + rank);
            entries[key] = (existing.Score + contrib, rank, existing.VectorRank);
        }

        for (var i = 0; i < vectorRankedKeys.Count; i++)
        {
            var key = vectorRankedKeys[i];
            if (entries.TryGetValue(key, out var existing) && existing.VectorRank.HasValue)
                continue;

            var rank = i + 1;
            var contrib = 1d / (k + rank);
            entries[key] = (existing.Score + contrib, existing.LexicalRank, rank);
        }

        return entries
            .Select(pair => new RrfCandidate(pair.Key, pair.Value.Score, pair.Value.LexicalRank, pair.Value.VectorRank))
            .OrderByDescending(candidate => Math.Round(candidate.Score, ScorePrecisionDigits))
            .ThenByDescending(candidate => (candidate.LexicalRank.HasValue ? 1 : 0) + (candidate.VectorRank.HasValue ? 1 : 0))
            .ThenBy(candidate => candidate.VectorRank ?? int.MaxValue)
            .ThenBy(candidate => candidate.LexicalRank ?? int.MaxValue)
            .ThenBy(candidate => candidate.Key, StringComparer.Ordinal)
            .ToArray();
    }
}

