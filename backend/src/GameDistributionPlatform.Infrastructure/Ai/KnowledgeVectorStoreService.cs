using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

/// <summary>
/// Full Vector Store CRUD & live synchronization service coordinating:
/// - SQL Server persisted AiKnowledgeChunks
/// - Version-aware InMemoryEmbeddingIndex
/// - IAiKnowledgeCacheInvalidator (snapshot + Layer-2 response cache invalidation)
/// Ensures edits to price, categories, description, or Publish/Archive status never leave stale chunks.
/// </summary>
public sealed class KnowledgeVectorStoreService(
    AppDbContext db,
    AiOptions options,
    InMemoryEmbeddingIndex embeddingIndex,
    IAiKnowledgeCacheInvalidator cacheInvalidator,
    ITextEmbeddingProvider? embeddingProvider = null,
    TimeProvider? clock = null,
    ILogger<KnowledgeVectorStoreService>? logger = null) : IKnowledgeVectorStore
{
    public EmbeddingVersionInfo? ActiveVersion => embeddingIndex.ActiveVersion;

    public void EnsureCompatibleVersion(EmbeddingVersionInfo expectedVersion) =>
        embeddingIndex.EnsureCompatibleVersion(expectedVersion);

    public async Task UpsertGameAsync(Guid gameId, CancellationToken cancellationToken = default)
    {
        // Always evict any prior in-memory vectors for this game immediately
        embeddingIndex.DeleteDocument(KnowledgeCatalog.Game, gameId);

        var catalog = new KnowledgeCatalog(db);
        var game = await KnowledgeCatalog
            .Project(catalog.Published().Where(item => item.Id == gameId))
            .SingleOrDefaultAsync(cancellationToken);

        var existingRows = await db.AiKnowledgeChunks
            .Where(row => row.SourceType == KnowledgeCatalog.Game && row.SourceId == gameId)
            .OrderBy(row => row.Ordinal)
            .ToListAsync(cancellationToken);

        // If the game does not exist or is Draft/Archived, delete its persisted chunks immediately
        if (game is null)
        {
            if (existingRows.Count > 0)
            {
                db.AiKnowledgeChunks.RemoveRange(existingRows);
                await db.SaveChangesAsync(cancellationToken);
            }

            cacheInvalidator.Invalidate();
            return;
        }

        var parts = KnowledgeCatalog.Split(KnowledgeCatalog.Document(game)).ToArray();
        var existingByOrdinal = existingRows.ToDictionary(row => row.Ordinal);
        var expectedVersion = options.CurrentEmbeddingVersion((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        embeddingIndex.EnsureCompatibleVersion(expectedVersion);

        var changedParts = new List<KnowledgePart>();
        foreach (var part in parts)
        {
            if (!existingByOrdinal.TryGetValue(part.Ordinal, out var row) ||
                !string.Equals(row.ContentHash, part.Hash, StringComparison.Ordinal) ||
                !string.Equals(row.EmbeddingModel, expectedVersion.EmbeddingModel, StringComparison.Ordinal) ||
                row.EmbeddingDimensions != expectedVersion.Dimension ||
                !KnowledgeVectors.IsValid(row.EmbeddingData, expectedVersion.Dimension))
            {
                changedParts.Add(part);
            }
        }

        var obsoleteRows = existingRows
            .Where(row => parts.All(part => part.Ordinal != row.Ordinal))
            .ToList();

        // Attempt live embedding upsert when provider is available, without ever failing game CRUD
        var upsertedFreshVectors = false;
        if (changedParts.Count > 0 && embeddingProvider is not null && options.EnableVectorSearch)
        {
            try
            {
                var vectors = await embeddingProvider.GenerateEmbeddingsAsync(
                    changedParts.Select(part => part.Content).ToArray(),
                    EmbeddingTask.Document,
                    cancellationToken);

                if (vectors.Count == changedParts.Count &&
                    vectors.All(vec => vec is not null && KnowledgeVectors.IsValid(vec, expectedVersion.Dimension)))
                {
                    var now = expectedVersion.EmbeddedAtUtc;
                    for (var i = 0; i < changedParts.Count; i++)
                    {
                        var part = changedParts[i];
                        var vector = vectors[i]!;
                        if (!existingByOrdinal.TryGetValue(part.Ordinal, out var row))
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
                        row.EmbeddingModel = expectedVersion.EmbeddingModel;
                        row.EmbeddingDimensions = expectedVersion.Dimension;
                        row.EmbeddingData = KnowledgeVectors.Encode(vector);
                        row.UpdatedAtUtc = now;

                        var key = HybridKnowledgeRetrievalService.BuildPartKey(part.Document.Type, part.Document.Id, part.Ordinal);
                        embeddingIndex.Preload(key, part.Hash, vector, expectedVersion);
                    }

                    upsertedFreshVectors = true;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(
                    "Live vector upsert for game {GameId} skipped ({ErrorType}); stale chunks purged and snapshot invalidated.",
                    gameId, ex.GetBaseException().GetType().Name);
            }
        }

        // Remove stale persisted rows that no longer match current content hash so cold starts never hydrate old vectors
        if (!upsertedFreshVectors && existingRows.Count > 0)
        {
            var staleRows = existingRows.Where(row =>
                changedParts.Any(part => part.Ordinal == row.Ordinal) ||
                obsoleteRows.Contains(row)).ToList();

            if (staleRows.Count > 0)
            {
                db.AiKnowledgeChunks.RemoveRange(staleRows);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        else if (upsertedFreshVectors || obsoleteRows.Count > 0)
        {
            if (obsoleteRows.Count > 0)
                db.AiKnowledgeChunks.RemoveRange(obsoleteRows);
            await db.SaveChangesAsync(cancellationToken);
        }

        cacheInvalidator.Invalidate();
    }

    public async Task DeleteDocumentAsync(string sourceType, Guid documentId, CancellationToken cancellationToken = default)
    {
        embeddingIndex.DeleteDocument(sourceType, documentId);

        var rows = await db.AiKnowledgeChunks
            .Where(row => row.SourceType == sourceType && row.SourceId == documentId)
            .ToListAsync(cancellationToken);

        if (rows.Count > 0)
        {
            db.AiKnowledgeChunks.RemoveRange(rows);
            await db.SaveChangesAsync(cancellationToken);
        }

        cacheInvalidator.Invalidate();
    }
}

