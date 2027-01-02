using GameDistributionPlatform.Application.Ai;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed record IndexedDocument(string Key, string ContentHash, string Text);
public sealed record VectorHit(string Key, double Similarity);
public sealed record EmbeddedVectorEntry(
    string Key,
    string ContentHash,
    float[] Vector,
    EmbeddingVersionInfo VersionInfo);

/// <summary>
/// Version-aware in-memory vector index backed by IMemoryCache keyed on
/// (EmbeddingModel, ModelVersion, Dimension, DocumentKey, ContentHash).
/// Enforces strict embedding model/version/dimension compatibility before every cosine
/// similarity comparison and supports per-document eviction for instant CRUD synchronization.
/// </summary>
public sealed class InMemoryEmbeddingIndex(
    IMemoryCache cache,
    AiOptions options,
    ILogger<InMemoryEmbeddingIndex>? logger = null) : IDisposable
{
    private readonly SemaphoreSlim docEmbedGate = new(1, 1);
    private readonly object registryLock = new();
    private readonly Dictionary<string, HashSet<string>> documentCacheKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> allDocumentCacheKeys = new(StringComparer.Ordinal);
    private long queryCacheEpoch;
    private EmbeddingVersionInfo? activeVersion;

    public int TrackedDocumentKeyCount
    {
        get
        {
            lock (registryLock)
                return allDocumentCacheKeys.Count;
        }
    }

    private static readonly MemoryCacheEntryOptions DocVectorEntryOptions = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(30),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(2)
    };

    private static readonly MemoryCacheEntryOptions QueryVectorEntryOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2)
    };

    public EmbeddingVersionInfo? ActiveVersion
    {
        get
        {
            lock (registryLock)
                return activeVersion;
        }
    }

    /// <summary>
    /// Verifies that the active cached index matches <paramref name="expectedVersion"/>.
    /// If the model, model version, or vector dimension changed, all cached vectors are evicted
    /// immediately so vectors from incompatible models are never mixed.
    /// </summary>
    public bool EnsureCompatibleVersion(EmbeddingVersionInfo expectedVersion)
    {
        List<string>? keysToEvict = null;
        EmbeddingVersionInfo? previous = null;

        lock (registryLock)
        {
            if (activeVersion is null)
            {
                activeVersion = expectedVersion;
                return true;
            }

            if (activeVersion.IsCompatibleWith(expectedVersion))
                return true;

            previous = activeVersion;
            keysToEvict = [.. allDocumentCacheKeys];
            allDocumentCacheKeys.Clear();
            documentCacheKeys.Clear();
            Interlocked.Increment(ref queryCacheEpoch);
            activeVersion = expectedVersion;
        }

        foreach (var key in keysToEvict)
            cache.Remove(key);

        logger?.LogWarning(
            "Embedding version mismatch detected ({OldModel}@{OldVersion}/{OldDim} -> {NewModel}@{NewVersion}/{NewDim}); evicted {Count} cached vectors for rebuild.",
            previous.EmbeddingModel, previous.ModelVersion, previous.Dimension,
            expectedVersion.EmbeddingModel, expectedVersion.ModelVersion, expectedVersion.Dimension,
            keysToEvict.Count);
        return false;
    }

    public void Preload(
        string documentKey,
        string contentHash,
        float[] vector,
        EmbeddingVersionInfo? versionInfo = null)
    {
        if (string.IsNullOrWhiteSpace(documentKey) || string.IsNullOrWhiteSpace(contentHash))
            return;

        var expected = options.CurrentEmbeddingVersion();
        var effectiveVersion = versionInfo ?? expected;

        // Strictly reject vectors from another model, model version, or invalid/mismatched dimension
        if (!string.Equals(effectiveVersion.EmbeddingModel, expected.EmbeddingModel, StringComparison.Ordinal) ||
            !string.Equals(effectiveVersion.ModelVersion, expected.ModelVersion, StringComparison.Ordinal) ||
            !KnowledgeVectors.IsValid(vector, effectiveVersion.Dimension))
        {
            logger?.LogWarning(
                "Rejected incompatible preloaded vector for {Key} (entry={EntryModel}@{EntryVersion}/{EntryDim}, expected={ExpectedModel}@{ExpectedVersion}/{ExpectedDim}, len={Len}).",
                documentKey,
                effectiveVersion.EmbeddingModel, effectiveVersion.ModelVersion, effectiveVersion.Dimension,
                expected.EmbeddingModel, expected.ModelVersion, expected.Dimension,
                vector?.Length ?? 0);
            return;
        }

        if (versionInfo is null && vector.Length != expected.Dimension)
            return;

        EnsureCompatibleVersion(effectiveVersion);
        StoreEntry(documentKey, contentHash, vector, effectiveVersion);
    }

    public void DeleteDocument(string sourceType, Guid documentId)
    {
        var prefix = BuildDocumentPrefix(sourceType, documentId);
        List<string>? toRemove = null;
        lock (registryLock)
        {
            if (documentCacheKeys.Remove(prefix, out var keys))
            {
                toRemove = [.. keys];
                foreach (var key in keys)
                    allDocumentCacheKeys.Remove(key);
            }
        }

        if (toRemove is null)
            return;

        foreach (var key in toRemove)
            cache.Remove(key);
    }

    public void ClearAll()
    {
        List<string> toRemove;
        lock (registryLock)
        {
            toRemove = [.. allDocumentCacheKeys];
            allDocumentCacheKeys.Clear();
            documentCacheKeys.Clear();
            Interlocked.Increment(ref queryCacheEpoch);
            activeVersion = null;
        }

        foreach (var key in toRemove)
            cache.Remove(key);
    }

    public bool TryGetCachedEntry(string documentKey, string contentHash, out EmbeddedVectorEntry? entry)
    {
        var expected = ActiveVersion ?? options.CurrentEmbeddingVersion();
        var cacheKey = BuildDocCacheKey(documentKey, contentHash, expected);
        if (cache.TryGetValue(cacheKey, out EmbeddedVectorEntry? cached) &&
            cached is not null &&
            cached.VersionInfo.IsCompatibleWith(expected))
        {
            entry = cached;
            return true;
        }

        entry = null;
        return false;
    }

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

        // 1. Obtain query embedding (cached briefly by normalized query text & active embedding version)
        var queryVector = await GetOrComputeQueryVectorAsync(query, embeddingProvider, cancellationToken);
        if (queryVector is null)
            return [];

        var searchVersion = new EmbeddingVersionInfo(
            options.EmbeddingIdentity,
            options.EmbeddingModelVersion,
            queryVector.Length,
            DateTime.UtcNow);
        EnsureCompatibleVersion(searchVersion);

        // 2. Collect version-compatible cached document vectors and identify cache misses
        var entries = new Dictionary<string, EmbeddedVectorEntry>(documents.Count, StringComparer.Ordinal);
        var missing = new List<IndexedDocument>();

        foreach (var doc in documents)
        {
            var cacheKey = BuildDocCacheKey(doc.Key, doc.ContentHash, searchVersion);
            if (TryGetCompatibleVector(cacheKey, searchVersion, queryVector.Length, out var cachedEntry))
            {
                entries[doc.Key] = cachedEntry!;
            }
            else
            {
                missing.Add(doc);
            }
        }

        // 3. Single-flight lock prevents cold-start thundering herd on concurrent requests
        if (missing.Count > 0)
        {
            await docEmbedGate.WaitAsync(cancellationToken);
            try
            {
                var stillMissing = new List<IndexedDocument>(missing.Count);
                foreach (var doc in missing)
                {
                    var cacheKey = BuildDocCacheKey(doc.Key, doc.ContentHash, searchVersion);
                    if (TryGetCompatibleVector(cacheKey, searchVersion, queryVector.Length, out var cachedEntry))
                    {
                        entries[doc.Key] = cachedEntry!;
                    }
                    else
                    {
                        stillMissing.Add(doc);
                    }
                }

                if (stillMissing.Count > 0)
                {
                    IReadOnlyList<float[]?>? computed = null;
                    try
                    {
                        computed = await embeddingProvider.GenerateEmbeddingsAsync(
                            stillMissing.Select(doc => doc.Text).ToArray(),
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
                        var count = Math.Min(stillMissing.Count, computed.Count);
                        var now = DateTime.UtcNow;
                        var stampedVersion = searchVersion with { EmbeddedAtUtc = now };
                        for (var i = 0; i < count; i++)
                        {
                            var vec = computed[i];
                            if (vec is null || vec.Length != queryVector.Length || !vec.All(float.IsFinite) || !vec.Any(v => v != 0))
                                continue;

                            var doc = stillMissing[i];
                            var stored = StoreEntry(doc.Key, doc.ContentHash, vec, stampedVersion);
                            entries[doc.Key] = stored;
                        }
                    }
                }
            }
            finally
            {
                docEmbedGate.Release();
            }
        }

        if (entries.Count == 0)
            return [];

        // 4. Pure C# Cosine Similarity with strict version & dimension guard before every comparison
        var hits = new List<VectorHit>();
        foreach (var (key, entry) in entries)
        {
            if (!entry.VersionInfo.IsCompatibleWith(searchVersion) || entry.Vector.Length != queryVector.Length)
                continue;

            var similarity = KnowledgeVectors.Cosine(queryVector, entry.Vector);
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

    private EmbeddedVectorEntry StoreEntry(
        string documentKey,
        string contentHash,
        float[] vector,
        EmbeddingVersionInfo versionInfo)
    {
        var cacheKey = BuildDocCacheKey(documentKey, contentHash, versionInfo);
        var entry = new EmbeddedVectorEntry(documentKey, contentHash, vector, versionInfo);
        var prefix = ExtractDocumentPrefix(documentKey);

        var entryOptions = new MemoryCacheEntryOptions
        {
            SlidingExpiration = DocVectorEntryOptions.SlidingExpiration,
            AbsoluteExpirationRelativeToNow = DocVectorEntryOptions.AbsoluteExpirationRelativeToNow
        };
        entryOptions.RegisterPostEvictionCallback((evictedKey, _, _, _) =>
        {
            if (evictedKey is not string keyStr) return;
            lock (registryLock)
            {
                allDocumentCacheKeys.Remove(keyStr);
                if (documentCacheKeys.TryGetValue(prefix, out var set))
                {
                    set.Remove(keyStr);
                    if (set.Count == 0)
                        documentCacheKeys.Remove(prefix);
                }
            }
        });

        cache.Set(cacheKey, entry, entryOptions);

        lock (registryLock)
        {
            allDocumentCacheKeys.Add(cacheKey);
            if (!documentCacheKeys.TryGetValue(prefix, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                documentCacheKeys[prefix] = set;
            }
            set.Add(cacheKey);
        }

        return entry;
    }

    private bool TryGetCompatibleVector(
        string cacheKey,
        EmbeddingVersionInfo expectedVersion,
        int expectedDimension,
        out EmbeddedVectorEntry? entry)
    {
        if (cache.TryGetValue(cacheKey, out EmbeddedVectorEntry? cached) &&
            cached is not null &&
            cached.VersionInfo.IsCompatibleWith(expectedVersion) &&
            cached.Vector.Length == expectedDimension)
        {
            entry = cached;
            return true;
        }

        entry = null;
        return false;
    }

    private async Task<float[]?> GetOrComputeQueryVectorAsync(
        string query,
        ITextEmbeddingProvider embeddingProvider,
        CancellationToken cancellationToken)
    {
        var normalized = AiIntentClassifier.Normalize(query);
        var epoch = Volatile.Read(ref queryCacheEpoch);
        var cacheKey = $"ai:qemb:{epoch}:{options.EmbeddingIdentity}:{options.EmbeddingModelVersion}:{options.Dimensions}:{normalized}";
        if (cache.TryGetValue(cacheKey, out float[]? cached) && cached is not null && cached.Length > 0)
            return cached;

        try
        {
            var vector = await embeddingProvider.GenerateEmbeddingAsync(query, EmbeddingTask.Query, cancellationToken);
            if (vector is null || vector.Length == 0 || !vector.All(float.IsFinite) || !vector.Any(v => v != 0))
                return null;

            // Query vectors expire automatically after 2 minutes without polluting allDocumentCacheKeys;
            // epoch bump on version change / ClearAll invalidates all prior query keys in O(1).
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

    private static string BuildDocCacheKey(string documentKey, string contentHash, EmbeddingVersionInfo version) =>
        $"ai:demb:{version.EmbeddingModel}:{version.ModelVersion}:{version.Dimension}:{documentKey}:{contentHash}";

    private static string BuildDocumentPrefix(string sourceType, Guid documentId) =>
        $"{sourceType}:{documentId:D}";

    private static string ExtractDocumentPrefix(string documentKey)
    {
        var lastColon = documentKey.LastIndexOf(':');
        return lastColon > 0 ? documentKey[..lastColon] : documentKey;
    }

    public void Dispose() => docEmbedGate.Dispose();
}
