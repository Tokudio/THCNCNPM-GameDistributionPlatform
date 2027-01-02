using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed class KnowledgeIndexGate
{
    internal SemaphoreSlim Lock { get; } = new(1, 1);
}

public sealed class KnowledgeIngestionService(
    AppDbContext db,
    IEmbeddingService embeddings,
    AiOptions options,
    TimeProvider clock,
    KnowledgeIndexGate gate,
    IAiKnowledgeCacheInvalidator? aiCacheInvalidator = null,
    InMemoryEmbeddingIndex? embeddingIndex = null,
    ILogger<KnowledgeIngestionService>? logger = null) : IKnowledgeIngestionService
{
    public async Task<KnowledgeIndexResult> ReindexAsync(CancellationToken cancellationToken)
    {
        options.RequireProvider();
        if (!await gate.Lock.WaitAsync(0, cancellationToken))
            throw new AiException(409, "ai_index_in_progress", "Đang cập nhật dữ liệu AI.");
        try
        {
            return await IndexAsync(cancellationToken);
        }
        finally
        {
            gate.Lock.Release();
        }
    }

    private async Task<KnowledgeIndexResult> IndexAsync(CancellationToken ct)
    {
        var catalog = new KnowledgeCatalog(db);
        var categoryGuide = await catalog.CategoryGuideAsync(ct);

        // Always collect all static Guides + CategoryGuide FIRST so large catalogs never evict platform docs.
        var guideParts = KnowledgeCatalog.Guides
            .Append(categoryGuide)
            .SelectMany(KnowledgeCatalog.Split)
            .ToArray();

        var maxChunks = Math.Max(guideParts.Length, options.MaxIndexedChunks);
        var maxGames = options.MaxCatalogScanGames;
        var games = await KnowledgeCatalog
            .Project(catalog.Published().OrderBy(game => game.Id).Take(maxGames + 1))
            .ToListAsync(ct);

        var gameParts = games
            .Take(maxGames)
            .Select(KnowledgeCatalog.Document)
            .SelectMany(KnowledgeCatalog.Split)
            .Take(maxChunks - guideParts.Length + 1)
            .ToArray();

        var parts = guideParts.Concat(gameParts).ToArray();
        if (parts.Length > maxChunks)
            throw new AiException(409, "ai_index_capacity", "Danh mục vượt giới hạn của chỉ mục AI hiện tại.");

        // Load ALL managed Game and Guide rows (without filtering by current guideIds) so removed/obsolete Guides
        // are guaranteed to be purged as orphan chunks rather than lingering permanently in SQL Server.
        var existingRows = await db.AiKnowledgeChunks
            .Where(row => row.SourceType == KnowledgeCatalog.Game || row.SourceType == KnowledgeCatalog.Guide)
            .Take(maxChunks + 1)
            .ToListAsync(ct);
        if (existingRows.Count > maxChunks)
            throw new AiException(409, "ai_index_capacity", "Chỉ mục AI vượt giới hạn cấu hình.");

        var existing = existingRows.ToDictionary(row => (row.SourceType, row.SourceId, row.Ordinal));
        var storageIdentity = options.EmbeddingStorageIdentity;

        var changes = new List<(KnowledgePart Part, AiKnowledgeChunk? Row)>();
        foreach (var part in parts)
        {
            var document = part.Document;
            existing.Remove((document.Type, document.Id, part.Ordinal), out var row);

            // Enforce strict ordinal match against "{Provider}:{Model}@{Version}" + Dimensions + ContentHash
            // so legacy unversioned rows or version bumps (v1 -> v2) always trigger clean re-embedding.
            if (row is null ||
                !string.Equals(row.ContentHash, part.Hash, StringComparison.Ordinal) ||
                !string.Equals(row.EmbeddingModel, storageIdentity, StringComparison.Ordinal) ||
                row.EmbeddingDimensions != options.Dimensions ||
                !KnowledgeVectors.IsValid(row.EmbeddingData, options.Dimensions))
            {
                changes.Add((part, row));
            }
        }

        var embeddedTotal = 0;
        var batchSize = Math.Clamp(options.EmbedBatchSize, 1, 100);
        var versionInfo = options.CurrentEmbeddingVersion(clock.GetUtcNow().UtcDateTime);
        embeddingIndex?.EnsureCompatibleVersion(versionInfo);

        // Batch embed + checkpoint SQL per batch so partial progress survives 429/timeout on 1,000+ game catalogs
        // and subsequent ReindexAsync() calls automatically reuse already-embedded chunks via ContentHash.
        try
        {
            foreach (var batch in changes.Chunk(batchSize))
            {
                ct.ThrowIfCancellationRequested();
                var batchTexts = batch.Select(change => change.Part.Content).ToArray();
                var vectors = await EmbedBatchWithRetryAsync(batchTexts, ct);
                if (vectors.Length != batch.Length || vectors.Any(vector => !KnowledgeVectors.IsValid(vector, options.Dimensions)))
                    throw new AiException(502, "ai_provider_response", "Embedding AI không hợp lệ.");

                var now = clock.GetUtcNow().UtcDateTime;
                var stampedVersion = options.CurrentEmbeddingVersion(now);
                for (var index = 0; index < batch.Length; index++)
                {
                    var (part, row) = batch[index];
                    if (row is null)
                    {
                        row = new AiKnowledgeChunk
                        {
                            SourceType = part.Document.Type,
                            SourceId = part.Document.Id,
                            Ordinal = part.Ordinal,
                            CreatedAtUtc = now
                        };
                        db.AiKnowledgeChunks.Add(row);
                    }

                    row.Title = part.Document.Title;
                    row.Content = part.Content;
                    row.SourceUrl = part.Document.Url;
                    row.ContentHash = part.Hash;
                    row.EmbeddingModel = storageIdentity;
                    row.EmbeddingDimensions = options.Dimensions;
                    row.EmbeddingData = KnowledgeVectors.Encode(vectors[index]);
                    row.UpdatedAtUtc = now;
                }

                await db.SaveChangesAsync(ct);

                if (embeddingIndex is not null)
                {
                    for (var index = 0; index < batch.Length; index++)
                    {
                        var part = batch[index].Part;
                        var key = HybridKnowledgeRetrievalService.BuildPartKey(part.Document.Type, part.Document.Id, part.Ordinal);
                        embeddingIndex.Preload(key, part.Hash, vectors[index], stampedVersion);
                    }
                }

                embeddedTotal += batch.Length;
            }
        }
        catch
        {
            if (embeddedTotal > 0)
                aiCacheInvalidator?.Invalidate();
            throw;
        }

        // Remove all obsolete / orphan Game & Guide chunks once indexing completes cleanly
        var removedCount = existing.Count;
        if (removedCount > 0)
        {
            db.AiKnowledgeChunks.RemoveRange(existing.Values);
            await db.SaveChangesAsync(ct);

            if (embeddingIndex is not null)
            {
                foreach (var removed in existing.Values)
                    embeddingIndex.DeleteDocument(removed.SourceType, removed.SourceId);
            }
        }

        aiCacheInvalidator?.Invalidate();
        return new(embeddedTotal, parts.Length - embeddedTotal, removedCount);
    }

    private async Task<float[][]> EmbedBatchWithRetryAsync(string[] batchTexts, CancellationToken ct)
    {
        var maxRetries = Math.Clamp(options.ReindexMaxRetries, 0, 5);
        var baseDelayMs = Math.Clamp(options.ReindexRetryBaseDelayMs, 0, 15_000);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await embeddings.EmbedAsync(batchTexts, EmbeddingTask.Document, ct);
            }
            catch (AiException ex) when (attempt < maxRetries && IsTransientBatchError(ex))
            {
                var delayMs = baseDelayMs > 0 ? baseDelayMs * (1 << attempt) : 0;
                logger?.LogWarning(
                    "Reindex embedding batch hit transient error ({Code}, HTTP {Status}); retrying attempt {Attempt}/{MaxRetries} after {DelayMs} ms.",
                    ex.Code, ex.Status, attempt + 1, maxRetries, delayMs);

                if (delayMs > 0)
                    await Task.Delay(delayMs, ct);
            }
        }
    }

    private static bool IsTransientBatchError(AiException ex) =>
        ex.Status is 429 or 503 ||
        ex.Code is "ai_provider_rate_limit" or "ai_provider_unavailable";
}
