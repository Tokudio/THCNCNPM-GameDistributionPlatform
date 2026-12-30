using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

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
    InMemoryEmbeddingIndex? embeddingIndex = null) : IKnowledgeIngestionService
{
    public async Task<KnowledgeIndexResult> ReindexAsync(CancellationToken cancellationToken)
    {
        options.RequireProvider();
        if (!await gate.Lock.WaitAsync(0, cancellationToken))
            throw new AiException(409, "ai_index_in_progress", "Đang cập nhật dữ liệu AI.");
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(90));
            try { return await IndexAsync(deadline.Token); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new AiException(504, "ai_index_timeout", "Cập nhật dữ liệu AI vượt quá thời gian cho phép.");
            }
        }
        finally
        {
            gate.Lock.Release();
        }
    }

    private async Task<KnowledgeIndexResult> IndexAsync(CancellationToken ct)
    {
        var catalog = new KnowledgeCatalog(db);
        var games = await KnowledgeCatalog.Project(catalog.Published().OrderBy(game => game.Id)
            .Take(KnowledgeCatalog.MaxChunks + 1)).ToListAsync(ct);
        var categoryGuide = await catalog.CategoryGuideAsync(ct);
        var parts = games.Select(KnowledgeCatalog.Document).Concat(KnowledgeCatalog.Guides).Append(categoryGuide)
            .SelectMany(KnowledgeCatalog.Split).Take(KnowledgeCatalog.MaxChunks + 1).ToArray();
        if (parts.Length > KnowledgeCatalog.MaxChunks)
            throw new AiException(409, "ai_index_capacity", "Danh mục vượt giới hạn của chỉ mục AI hiện tại.");

        var guideIds = KnowledgeCatalog.Guides.Select(guide => guide.Id).Append(categoryGuide.Id).ToArray();
        var existing = (await db.AiKnowledgeChunks
            .Where(row => row.SourceType == KnowledgeCatalog.Game ||
                row.SourceType == KnowledgeCatalog.Guide && guideIds.Contains(row.SourceId))
            .Take(KnowledgeCatalog.MaxChunks + 1).ToListAsync(ct))
            .ToDictionary(row => (row.SourceType, row.SourceId, row.Ordinal));
        if (existing.Count > KnowledgeCatalog.MaxChunks)
            throw new AiException(409, "ai_index_capacity", "Chỉ mục AI vượt giới hạn cấu hình.");
        var changes = new List<(KnowledgePart Part, AiKnowledgeChunk? Row)>();
        foreach (var part in parts)
        {
            var document = part.Document;
            existing.Remove((document.Type, document.Id, part.Ordinal), out var row);
            if (row?.ContentHash != part.Hash || row.EmbeddingModel != options.EmbeddingIdentity ||
                row.EmbeddingDimensions != options.Dimensions || !KnowledgeVectors.IsValid(row.EmbeddingData, options.Dimensions))
                changes.Add((part, row));
        }

        var newVectors = new List<float[]>(changes.Count);
        foreach (var batch in changes.Chunk(12))
        {
            var vectors = await embeddings.EmbedAsync(batch.Select(change => change.Part.Content).ToArray(), EmbeddingTask.Document, ct);
            if (vectors.Length != batch.Length || vectors.Any(vector => !KnowledgeVectors.IsValid(vector, options.Dimensions)))
                throw new AiException(502, "ai_provider_response", "Embedding AI không hợp lệ.");
            newVectors.AddRange(vectors);
        }

        // Do not modify tracked rows until all provider calls have completed successfully.
        var now = clock.GetUtcNow().UtcDateTime;
        for (var index = 0; index < changes.Count; index++)
        {
            var (part, row) = changes[index];
            if (row is null)
            {
                row = new AiKnowledgeChunk
                {
                    SourceType = part.Document.Type, SourceId = part.Document.Id, Ordinal = part.Ordinal, CreatedAtUtc = now
                };
                db.AiKnowledgeChunks.Add(row);
            }
            row.Title = part.Document.Title;
            row.Content = part.Content;
            row.SourceUrl = part.Document.Url;
            row.ContentHash = part.Hash;
            row.EmbeddingModel = options.EmbeddingIdentity;
            row.EmbeddingDimensions = options.Dimensions;
            row.EmbeddingData = KnowledgeVectors.Encode(newVectors[index]);
            row.UpdatedAtUtc = now;
        }

        db.AiKnowledgeChunks.RemoveRange(existing.Values);
        await db.SaveChangesAsync(ct);

        if (embeddingIndex is not null)
        {
            var versionInfo = options.CurrentEmbeddingVersion(now);
            embeddingIndex.EnsureCompatibleVersion(versionInfo);

            foreach (var removed in existing.Values)
                embeddingIndex.DeleteDocument(removed.SourceType, removed.SourceId);

            for (var index = 0; index < changes.Count; index++)
            {
                var part = changes[index].Part;
                var key = HybridKnowledgeRetrievalService.BuildPartKey(part.Document.Type, part.Document.Id, part.Ordinal);
                embeddingIndex.Preload(key, part.Hash, newVectors[index], versionInfo);
            }
        }

        aiCacheInvalidator?.Invalidate();
        return new(changes.Count, parts.Length - changes.Count, existing.Count);
    }
}
