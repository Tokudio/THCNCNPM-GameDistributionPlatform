using GameDistributionPlatform.Application.Ai;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed record IndexedDocument(string Key, string ContentHash, string Text);
public sealed record VectorHit(string Key, double Similarity);

/// <summary>
/// In-memory vector index backed by IMemoryCache keyed on (DocumentKey, ContentHash).
/// Reuses cached vectors across document reloads and computes exact cosine similarity in pure C#.
/// Gracefully degrades to empty results if vector search is disabled or the embedding provider fails.
/// </summary>
public sealed class InMemoryEmbeddingIndex(
    IMemoryCache cache,
    AiOptions options,
    ILogger<InMemoryEmbeddingIndex>? logger = null)
{
    private static readonly MemoryCacheEntryOptions DocVectorEntryOptions = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(30),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(2)
    };

    private static readonly MemoryCacheEntryOptions QueryVectorEntryOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2)
    };

    public async Task<IReadOnlyList<VectorHit>> SearchAsync(
        string query,
        IReadOnlyList<IndexedDocument> documents,
        ITextEmbeddingProvider? embeddingProvider,
        CancellationToken cancellationToken = default)
    {
        if (!options.EnableVectorSearch || embeddingProvider is null ||
            string.IsNullOrWhiteSpace(query) || documents.Count == 0)
        {
            return [];
        }

        // 1. Obtain query embedding (cached briefly by normalized query text)
        var queryVector = await GetOrComputeQueryVectorAsync(query, embeddingProvider, cancellationToken);
        if (queryVector is null)
            return [];

        // 2. Collect cached document vectors and identify cache misses by (DocumentKey, ContentHash)
        var vectors = new Dictionary<string, float[]>(documents.Count, StringComparer.Ordinal);
        var missing = new List<IndexedDocument>();

        foreach (var doc in documents)
        {
            var cacheKey = BuildDocCacheKey(doc.Key, doc.ContentHash);
            if (cache.TryGetValue(cacheKey, out float[]? cached) && cached is not null && cached.Length == queryVector.Length)
            {
                vectors[doc.Key] = cached;
            }
            else
            {
                missing.Add(doc);
            }
        }

        // 3. Embed only uncached or modified documents
        if (missing.Count > 0)
        {
            IReadOnlyList<float[]?>? computed = null;
            try
            {
                computed = await embeddingProvider.GenerateEmbeddingsAsync(
                    missing.Select(doc => doc.Text).ToArray(),
                    EmbeddingTask.Document,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    "Document embedding batch failed ({ErrorType}); continuing with available vectors and BM25.",
                    ex.GetBaseException().GetType().Name);
            }

            if (computed is not null)
            {
                var count = Math.Min(missing.Count, computed.Count);
                for (var i = 0; i < count; i++)
                {
                    var vec = computed[i];
                    if (vec is null || vec.Length != queryVector.Length || !vec.All(float.IsFinite) || !vec.Any(v => v != 0))
                        continue;

                    var doc = missing[i];
                    cache.Set(BuildDocCacheKey(doc.Key, doc.ContentHash), vec, DocVectorEntryOptions);
                    vectors[doc.Key] = vec;
                }
            }
        }

        if (vectors.Count == 0)
            return [];

        // 4. Pure C# Cosine Similarity + minimum relevance threshold
        var hits = new List<VectorHit>();
        foreach (var (key, docVector) in vectors)
        {
            var similarity = KnowledgeVectors.Cosine(queryVector, docVector);
            if (similarity >= options.MinimumSimilarity)
            {
                hits.Add(new VectorHit(key, similarity));
            }
        }

        return hits
            .OrderByDescending(hit => Math.Round(hit.Similarity, 12))
            .ThenBy(hit => hit.Key, StringComparer.Ordinal)
            .ToArray();
    }

    private async Task<float[]?> GetOrComputeQueryVectorAsync(
        string query,
        ITextEmbeddingProvider embeddingProvider,
        CancellationToken cancellationToken)
    {
        var normalized = AiIntentClassifier.Normalize(query);
        var cacheKey = $"ai:qemb:{options.EmbeddingIdentity}:{options.Dimensions}:{normalized}";
        if (cache.TryGetValue(cacheKey, out float[]? cached) && cached is not null && cached.Length > 0)
            return cached;

        try
        {
            var vector = await embeddingProvider.GenerateEmbeddingAsync(query, EmbeddingTask.Query, cancellationToken);
            if (vector is null || vector.Length == 0 || !vector.All(float.IsFinite) || !vector.Any(v => v != 0))
                return null;

            cache.Set(cacheKey, vector, QueryVectorEntryOptions);
            return vector;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger?.LogWarning(
                "Query embedding failed ({ErrorType}); falling back to lexical BM25 retrieval.",
                ex.GetBaseException().GetType().Name);
            return null;
        }
    }

    public static double CosineSimilarity(float[] left, float[] right) =>
        KnowledgeVectors.Cosine(left, right);

    private string BuildDocCacheKey(string documentKey, string contentHash) =>
        $"ai:demb:{options.EmbeddingIdentity}:{options.Dimensions}:{documentKey}:{contentHash}";
}

