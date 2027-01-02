using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using GameDistributionPlatform.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed class KnowledgeRetrievalService(AppDbContext db, IEmbeddingService embeddings, AiOptions options,
    ILogger<KnowledgeRetrievalService>? logger = null)
    : IKnowledgeRetrievalService
{
    private const int ContextLimit = 4500;

    public async Task<IReadOnlyList<KnowledgeContext>> RetrieveAsync(string question, CancellationToken cancellationToken)
    {
        var identity = options.EmbeddingStorageIdentity;
        List<AiKnowledgeChunk> candidates;
        using (new AiStageTiming(logger, "sql_candidates"))
            candidates = await db.AiKnowledgeChunks.AsNoTracking()
            .Where(row => row.EmbeddingModel == identity && row.EmbeddingDimensions == options.Dimensions)
            .Where(row => row.SourceType == KnowledgeCatalog.Guide || row.SourceType == KnowledgeCatalog.Game &&
                db.Games.Any(game => game.Id == row.SourceId && game.Status == GameStatus.Published))
            .OrderBy(row => row.SourceType).ThenBy(row => row.SourceId).ThenBy(row => row.Ordinal)
            .Take(options.MaxIndexedChunks + 1).ToListAsync(cancellationToken);
        if (candidates.Count > options.MaxIndexedChunks)
            throw new AiException(503, "ai_index_capacity", "Chỉ mục AI vượt giới hạn cấu hình.");
        // Validate the identity ordinally as SQL Server may use case-insensitive collation.
        candidates.RemoveAll(row => row.EmbeddingModel != identity || !KnowledgeVectors.IsValid(row.EmbeddingData, options.Dimensions));
        if (candidates.Count == 0)
            throw new AiException(503, "ai_index_empty", "Trợ lý AI đang chờ lập chỉ mục dữ liệu.");

        float[][] vector;
        using (new AiStageTiming(logger, "query_embedding"))
            vector = await embeddings.EmbedAsync([question], EmbeddingTask.Query, cancellationToken);
        if (vector.Length != 1 || !KnowledgeVectors.IsValid(vector[0], options.Dimensions))
            throw new AiException(502, "ai_provider_response", "Embedding AI không hợp lệ.");
        (AiKnowledgeChunk Row, double Score)[] ranked;
        using (new AiStageTiming(logger, "semantic_rank"))
            ranked = candidates.Select(row => (Row: row, Score: KnowledgeVectors.Cosine(vector[0], row.EmbeddingData)))
                .Where(item => item.Score >= options.MinimumSimilarity)
                .OrderByDescending(item => Math.Round(item.Score, 12))
                .ThenBy(item => item.Row.SourceType, StringComparer.Ordinal)
                .ThenBy(item => item.Row.SourceId)
                .ThenBy(item => item.Row.Ordinal)
                .ToArray();
        if (ranked.Length == 0) return [];
        Dictionary<Guid, PublicGame> games;
        KnowledgeDocument categoryGuide;
        using (new AiStageTiming(logger, "sql_context"))
        {
            games = await LoadGamesAsync(ranked.Where(item => item.Row.SourceType == KnowledgeCatalog.Game)
                .Select(item => item.Row.SourceId).Distinct().ToArray(), cancellationToken);
            categoryGuide = await new KnowledgeCatalog(db).CategoryGuideAsync(cancellationToken);
        }
        using var constructionTiming = new AiStageTiming(logger, "context_construction");
        var allowed = games.Values.Select(KnowledgeCatalog.Document).Concat(KnowledgeCatalog.Guides).Append(categoryGuide)
            .SelectMany(KnowledgeCatalog.Split).ToDictionary(part => (part.Document.Type, part.Document.Id, part.Ordinal));
        var results = new List<KnowledgeContext>();
        var length = 0;
        foreach (var (row, _) in ranked)
        {
            if (!allowed.TryGetValue((row.SourceType, row.SourceId, row.Ordinal), out var part) ||
                row.ContentHash != part.Hash || row.Content != part.Content)
                continue;
            games.TryGetValue(row.SourceId, out var game);
            var content = row.SourceType == KnowledgeCatalog.Game && game is not null
                ? part.Content + "\n" + KnowledgeCatalog.CurrentPrice(game) : part.Content;
            var document = part.Document;
            // A single source may consume at most two slots so recommendations can include alternatives.
            if (results.Count(item => item.Source.Url == document.Url && item.Source.Title == document.Title) == 2 ||
                length + content.Length + document.Title.Length > ContextLimit) continue;
            var version = game is not null ? Version(game) : document.Id == categoryGuide.Id ? categoryGuide.Content : null;
            results.Add(new(new(document.Title, document.Url, document.Type), content,
                document.Type == KnowledgeCatalog.Game ? game?.Id : null, version));
            length += content.Length + document.Title.Length;
            if (results.Count == options.TopK) break;
        }
        logger?.LogInformation("AI retrieval candidate count {Candidates} ranked {Ranked} selected {Selected} context chars {ContextChars}",
            candidates.Count, ranked.Length, results.Count, length);
        return results;
    }

    public async Task<bool> AreCurrentAsync(IReadOnlyList<KnowledgeContext> context, CancellationToken cancellationToken)
    {
        var relevant = context.Where(item => item.GameId.HasValue).ToArray();
        var games = await LoadGamesAsync(relevant.Select(item => item.GameId!.Value).Distinct().ToArray(), cancellationToken);
        if (!relevant.All(item => games.TryGetValue(item.GameId!.Value, out var game) && item.Version == Version(game)))
            return false;
        var guide = context.FirstOrDefault(item => !item.GameId.HasValue && item.Version is not null);
        return guide is null || guide.Version == (await new KnowledgeCatalog(db).CategoryGuideAsync(cancellationToken)).Content;
    }

    private Task<Dictionary<Guid, PublicGame>> LoadGamesAsync(Guid[] ids, CancellationToken ct) =>
        ids.Length == 0 ? Task.FromResult(new Dictionary<Guid, PublicGame>())
            : KnowledgeCatalog.Project(new KnowledgeCatalog(db).Published().Where(game => ids.Contains(game.Id)))
                .ToDictionaryAsync(game => game.Id, ct);

    private static string Version(PublicGame game)
    {
        var document = KnowledgeCatalog.Document(game);
        return document.Title + "\n" + document.Content + "\n" + KnowledgeCatalog.CurrentPrice(game);
    }
}
