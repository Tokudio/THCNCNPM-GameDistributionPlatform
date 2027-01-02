using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Ai;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Services;
using GameDistributionPlatform.Infrastructure.Tests.AuthService.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace GameDistributionPlatform.Infrastructure.Tests.Ai;

/// <summary>
/// P0 verification tests proving scale readiness (1,000+ game architecture),
/// Guide protection beyond the old 192 cap, batch + retry + checkpointed Reindex,
/// zero-migration Embedding Version Drift protection, orphan Guide cleanup,
/// TotalMatchedGamesCount disclosure, CategoryService live sync, price-only RAM
/// vector preservation, and bounded query embedding tracking.
/// </summary>
public sealed class RagScaleAndIndexingP0Tests
{
    private static readonly Guid GuideRefundId = new("888aa614-1d56-42a4-8db3-7c349f770011");
    private static readonly Guid GuideWalletId = new("888aa614-1d56-42a4-8db3-7c349f770009");
    private static readonly Guid GuideForgotOtpId = new("888aa614-1d56-42a4-8db3-7c349f770013");
    private static readonly Guid CategoryGuideId = new("888aa614-1d56-42a4-8db3-7c349f770007");
    private const string SourceTypeGuide = "Guide";
    private const string SourceTypeGame = "Game";
    private const int StaticGuideCount = 19;

    private static AiOptions CreateOptions(
        int dimensions = 8,
        string modelVersion = "v1",
        int maxIndexedChunks = AiOptions.DefaultMaxIndexedChunks,
        int maxCatalogScanGames = AiOptions.DefaultMaxCatalogScanGames,
        int embedBatchSize = AiOptions.DefaultEmbedBatchSize,
        int reindexMaxRetries = 2,
        int reindexRetryBaseDelayMs = 1) => new()
    {
        Provider = "Gemini",
        ApiKey = "offline-p0-test-key",
        FreeTierConfirmed = true,
        EmbeddingModel = "gemini-embedding-001",
        EmbeddingModelVersion = modelVersion,
        ChatModel = "gemini-3.5-flash-lite",
        Dimensions = dimensions,
        TopK = 5,
        CandidateTopK = 20,
        UseReranking = true,
        RetrievalMode = RagRetrievalMode.HybridWithFilter,
        MinimumSimilarity = 0.20,
        EnableVectorSearch = true,
        EnableResponseCache = false,
        RrfK = 60,
        MaxIndexedChunks = maxIndexedChunks,
        MaxCatalogScanGames = maxCatalogScanGames,
        EmbedBatchSize = embedBatchSize,
        ReindexMaxRetries = reindexMaxRetries,
        ReindexRetryBaseDelayMs = reindexRetryBaseDelayMs
    };

    [Fact]
    public async Task LargeCatalog250Games_ProtectsAll19GuidesBatchesReindexWithout409AndDiscoverySeesAllGames()
    {
        using var testDb = new SqliteAuthTestDb();
        await using var db = testDb.CreateContext();

        var catAction = new Category { Id = Guid.Parse("55000000-0000-0000-0000-000000000001"), Name = "Action", Slug = "action", IsActive = true };
        var catHorror = new Category { Id = Guid.Parse("55000000-0000-0000-0000-000000000002"), Name = "Horror", Slug = "horror", IsActive = true };
        db.Categories.AddRange(catAction, catHorror);

        const int totalGames = 250; // Exceeds old MaxChunks = 192 cap
        for (var i = 1; i <= totalGames; i++)
        {
            var cat = i <= 240 ? catAction : catHorror;
            var game = new Game
            {
                Id = Guid.Parse($"56000000-0000-0000-0000-{i:D12}"),
                Title = $"Catalog Scale Game {i:D3}",
                Slug = $"catalog-scale-game-{i:D3}",
                Description = $"Tựa game kiểm thử quy mô lớn số {i} trên GameVault.",
                Price = 50_000m + (i * 1000m),
                Currency = "VND",
                DiscountPercent = 0,
                Status = GameStatus.Published
            };
            db.Games.Add(game);
            db.GameCategories.Add(new GameCategory { Game = game, GameId = game.Id, Category = cat, CategoryId = cat.Id });
        }
        await db.SaveChangesAsync();

        var options = CreateOptions(dimensions: 8, embedBatchSize: 50);
        var batchEmbedder = new SpyBatchEmbeddingService(dimensions: 8);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new AiKnowledgeCacheInvalidator();
        using var index = new InMemoryEmbeddingIndex(cache, options);

        // 1. ReindexAsync must NOT throw 409 ai_index_capacity, must batch by EmbedBatchSize=50, and must persist ALL 19 Guides + CategoryGuide + 250 games
        var ingestion = new KnowledgeIngestionService(db, batchEmbedder, options, TimeProvider.System, new(), invalidator, index);
        var result = await ingestion.ReindexAsync(default);

        var expectedMinChunks = StaticGuideCount + 1 + totalGames;
        Assert.True(result.Embedded >= expectedMinChunks, $"Expected >= {expectedMinChunks} embedded chunks, got {result.Embedded}.");
        Assert.Equal(0, result.Removed);
        Assert.InRange(batchEmbedder.BatchCalls, 5, 8); // ~270 chunks / 50 = 6 calls (vs 270 sequential calls before P0!)
        Assert.All(batchEmbedder.BatchSizes, size => Assert.InRange(size, 1, 50));

        var persistedGuideIds = await db.AiKnowledgeChunks.AsNoTracking()
            .Where(row => row.SourceType == SourceTypeGuide)
            .Select(row => row.SourceId)
            .Distinct()
            .ToListAsync();
        Assert.Equal(StaticGuideCount + 1, persistedGuideIds.Count); // All 19 static Guides + CategoryGuide preserved
        Assert.Contains(GuideRefundId, persistedGuideIds);
        Assert.Contains(GuideWalletId, persistedGuideIds);
        Assert.Contains(GuideForgotOtpId, persistedGuideIds);
        Assert.Contains(CategoryGuideId, persistedGuideIds);

        var persistedGameCount = await db.AiKnowledgeChunks.AsNoTracking()
            .Where(row => row.SourceType == SourceTypeGame)
            .Select(row => row.SourceId)
            .Distinct()
            .CountAsync();
        Assert.Equal(totalGames, persistedGameCount);

        // 2. HybridKnowledgeRetrievalService snapshot MUST retain all 19 Guides even with 250 games (>192)
        var retrieval = new HybridKnowledgeRetrievalService(db, options, cache, invalidator, index, batchEmbedder);
        var refundBreakdown = await retrieval.EvaluateRetrievalAsync("chính sách hoàn tiền trong 2 ngày", default);
        Assert.Contains(refundBreakdown.SelectedChunks ?? [], chunk => chunk.Metadata.DocumentId == GuideRefundId);

        // Even under a tight artificial MaxIndexedChunks=40 cap, all 19 Guides + CategoryGuide MUST STILL be loaded first!
        var tightOptions = CreateOptions(dimensions: 8, maxIndexedChunks: 40);
        using var tightCache = new MemoryCache(new MemoryCacheOptions());
        using var tightIndex = new InMemoryEmbeddingIndex(tightCache, tightOptions);
        var tightRetrieval = new HybridKnowledgeRetrievalService(db, tightOptions, tightCache, new AiKnowledgeCacheInvalidator(), tightIndex, batchEmbedder);
        var tightRefund = await tightRetrieval.EvaluateRetrievalAsync("chính sách hoàn tiền trong 2 ngày", default);
        Assert.Contains(tightRefund.SelectedChunks ?? [], chunk => chunk.Metadata.DocumentId == GuideRefundId);

        // 3. AiGameDiscoveryService must scan all 250 games instead of truncating at 192 (0 LLM calls)
        var discovery = new AiGameDiscoveryService(db, new AiContextResolver(db), options: options);
        var rag = new RagChatService(options, retrieval, new Failing503Completion(), discovery);
        var countResponse = await rag.AskAsync(new("hiện tại web có bao nhiêu game ?"), default);
        Assert.Contains("250 trò chơi", countResponse.Answer);
    }

    [Fact]
    public async Task ReindexRetriesTransient429AndCleansUpOrphanGuideChunks()
    {
        using var testDb = new SqliteAuthTestDb();
        await using var db = testDb.CreateContext();

        var cat = new Category { Id = Guid.Parse("55000000-0000-0000-0000-000000000010"), Name = "Strategy", Slug = "strategy", IsActive = true };
        db.Categories.Add(cat);
        var game = new Game
        {
            Id = Guid.Parse("56000000-0000-0000-0000-000000000501"),
            Title = "Transient Retry Game",
            Slug = "transient-retry-game",
            Description = "Game kiểm thử retry 429 và dọn guide mồ côi.",
            Price = 100_000m,
            Currency = "VND",
            Status = GameStatus.Published
        };
        db.Games.Add(game);
        db.GameCategories.Add(new GameCategory { Game = game, GameId = game.Id, Category = cat, CategoryId = cat.Id });

        // Seed an obsolete orphan Guide chunk with an unknown GUID that is no longer in KnowledgeCatalog.Guides
        var orphanGuideId = Guid.Parse("99999999-9999-9999-9999-999999999999");
        db.AiKnowledgeChunks.Add(new AiKnowledgeChunk
        {
            SourceType = SourceTypeGuide,
            SourceId = orphanGuideId,
            Ordinal = 0,
            Title = "Obsolete Legacy Policy",
            Content = "Chính sách cũ không còn hiệu lực.",
            SourceUrl = "/legacy-policy",
            ContentHash = "legacy-hash",
            EmbeddingModel = "Gemini:gemini-embedding-001@v1",
            EmbeddingDimensions = 8,
            EmbeddingData = EncodeVector([1, 0, 0, 0, 0, 0, 0, 0]),
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var options = CreateOptions(dimensions: 8, embedBatchSize: 15, reindexMaxRetries: 2, reindexRetryBaseDelayMs: 1);
        var flakyEmbedder = new SpyBatchEmbeddingService(dimensions: 8) { Transient429FailuresBeforeSuccess = 1 };
        var ingestion = new KnowledgeIngestionService(db, flakyEmbedder, options, TimeProvider.System, new());

        var result = await ingestion.ReindexAsync(default);

        Assert.True(result.Embedded > 0);
        Assert.Equal(1, result.Removed);
        Assert.Equal(1, flakyEmbedder.TransientFailuresThrown);
        Assert.Null(await db.AiKnowledgeChunks.AsNoTracking().SingleOrDefaultAsync(row => row.SourceId == orphanGuideId));
    }

    [Fact]
    public async Task EmbeddingVersionBumpV1ToV2_RefusesHydratingOldSqlRowsAndReembedsCleanlyWithoutMigration()
    {
        using var testDb = new SqliteAuthTestDb();
        await using var db = testDb.CreateContext();

        var cat = new Category { Id = Guid.Parse("55000000-0000-0000-0000-000000000020"), Name = "RPG", Slug = "rpg", IsActive = true };
        db.Categories.Add(cat);
        var game = new Game
        {
            Id = Guid.Parse("56000000-0000-0000-0000-000000000601"),
            Title = "Version Drift Chronicles",
            Slug = "version-drift-chronicles",
            Description = "Game nhập vai kiểm chứng chống trôi phiên bản embedding v1 sang v2.",
            Price = 150_000m,
            Currency = "VND",
            Status = GameStatus.Published
        };
        db.Games.Add(game);
        db.GameCategories.Add(new GameCategory { Game = game, GameId = game.Id, Category = cat, CategoryId = cat.Id });
        await db.SaveChangesAsync();

        // 1. Index with v1 -> persisted EmbeddingModel must be "Gemini:gemini-embedding-001@v1"
        var v1Options = CreateOptions(dimensions: 8, modelVersion: "v1");
        var v1Embedder = new SpyBatchEmbeddingService(dimensions: 8);
        var v1Result = await new KnowledgeIngestionService(db, v1Embedder, v1Options, TimeProvider.System, new()).ReindexAsync(default);
        Assert.True(v1Result.Embedded > 0);

        var v1Rows = await db.AiKnowledgeChunks.ToListAsync();
        Assert.All(v1Rows, row => Assert.Equal("Gemini:gemini-embedding-001@v1", row.EmbeddingModel));

        // Also simulate a legacy pre-P0 unversioned row ("Gemini:gemini-embedding-001" without "@v1")
        var gameRow = v1Rows.First(row => row.SourceId == game.Id);
        gameRow.EmbeddingModel = v1Options.EmbeddingIdentity; // Legacy unversioned format
        await db.SaveChangesAsync();

        // 2. Cold boot with v2 options (SAME model name "gemini-embedding-001", bumped EmbeddingModelVersion = "v2")
        //    HybridKnowledgeRetrievalService MUST refuse hydrating ANY v1 or legacy unversioned SQL row!
        var v2Options = CreateOptions(dimensions: 8, modelVersion: "v2");
        using var coldCache = new MemoryCache(new MemoryCacheOptions());
        using var coldIndex = new InMemoryEmbeddingIndex(coldCache, v2Options);
        var spyV2Embedder = new SpyBatchEmbeddingService(dimensions: 8);
        var retrieval = new HybridKnowledgeRetrievalService(
            db, v2Options, coldCache, new AiKnowledgeCacheInvalidator(), coldIndex, spyV2Embedder);

        var breakdown = await retrieval.EvaluateRetrievalAsync(
            "Version Drift Chronicles",
            new RagRetrievalOptions(RagRetrievalMode.Hybrid, UseReranking: false, CandidateTopK: 20, FinalTopN: 5),
            default);
        Assert.True(breakdown.VectorSearchUsed);
        // Because all SQL rows are v1 or legacy unversioned, cold start must re-embed all documents instead of hydrating stale vectors
        Assert.True(spyV2Embedder.DocumentItemsEmbedded >= v1Rows.Count,
            $"Expected >= {v1Rows.Count} document embeddings on v2 cold start (0 hydrated from v1/legacy SQL), got {spyV2Embedder.DocumentItemsEmbedded}.");

        // 3. ReindexAsync with v2 must detect drift on ALL v1 + legacy rows (Reused == 0) and stamp "@v2"
        var reindexV2Embedder = new SpyBatchEmbeddingService(dimensions: 8);
        var v2Result = await new KnowledgeIngestionService(db, reindexV2Embedder, v2Options, TimeProvider.System, new()).ReindexAsync(default);
        Assert.Equal(0, v2Result.Reused);
        Assert.Equal(v1Rows.Count, v2Result.Embedded);

        var v2Rows = await db.AiKnowledgeChunks.AsNoTracking().ToListAsync();
        Assert.All(v2Rows, row => Assert.Equal("Gemini:gemini-embedding-001@v2", row.EmbeddingModel));
    }

    [Fact]
    public async Task FilteredQueryExceedingTopN_InjectsTotalMatchedGamesCountIntoPromptAndExtractiveFallback()
    {
        using var testDb = new SqliteAuthTestDb();
        await using var db = testDb.CreateContext();

        var catHorror = new Category { Id = Guid.Parse("55000000-0000-0000-0000-000000000030"), Name = "Horror", Slug = "horror", IsActive = true };
        db.Categories.Add(catHorror);

        const int totalHorrorUnder200k = 15;
        for (var i = 1; i <= totalHorrorUnder200k; i++)
        {
            var game = new Game
            {
                Id = Guid.Parse($"57000000-0000-0000-0000-{i:D12}"),
                Title = $"Horror Filter Game {i:D2}",
                Slug = $"horror-filter-game-{i:D2}",
                Description = $"Game kinh dị sinh tồn tâm lý số {i} giá mềm.",
                Price = 30_000m + (i * 5_000m), // 35,000 .. 105,000 VND (all under 200k)
                Currency = "VND",
                Status = GameStatus.Published
            };
            db.Games.Add(game);
            db.GameCategories.Add(new GameCategory { Game = game, GameId = game.Id, Category = catHorror, CategoryId = catHorror.Id });
        }
        await db.SaveChangesAsync();

        var options = CreateOptions(dimensions: 8);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new AiKnowledgeCacheInvalidator();
        using var index = new InMemoryEmbeddingIndex(cache, options);
        var embedder = new SpyBatchEmbeddingService(dimensions: 8);
        var retrieval = new HybridKnowledgeRetrievalService(db, options, cache, invalidator, index, embedder, reranker: new HybridRagReranker());

        const string query = "game kinh dị dưới 200k";
        var breakdown = await retrieval.EvaluateRetrievalAsync(query, default);

        // 1. Retrieval returns Top-5 contexts, while preserving full matched count = 15 before truncation
        Assert.Equal(5, breakdown.Contexts.Count);
        Assert.Equal(totalHorrorUnder200k, breakdown.TotalMatchedGamesCount);
        Assert.All(breakdown.Contexts, ctx => Assert.Equal(totalHorrorUnder200k, ctx.TotalMatchedGamesCount));

        // 2. GroundedChatPrompt.Input MUST inject <catalog_filter_summary> disclosing 15 total vs 5 shown
        var promptInput = GroundedChatPrompt.Input(query, breakdown.Contexts);
        Assert.Contains("<catalog_filter_summary>", promptInput);
        Assert.Contains("15", promptInput);
        Assert.Contains("5", promptInput);

        // 3. Extractive fallback (when Gemini returns 503) MUST also disclose 5/15 so user is never misled
        var failingCompletion = new Failing503Completion();
        var rag = new RagChatService(options, retrieval, failingCompletion, new AiGameDiscoveryService(db, new AiContextResolver(db), options: options));
        var fallbackResp = await rag.AskAsync(new(query), default);

        Assert.Contains("15 trò chơi phù hợp", fallbackResp.Answer);
        Assert.Contains("5 trò chơi tiêu biểu", fallbackResp.Answer);
        Assert.Equal(5, fallbackResp.Sources.Count);
    }

    [Fact]
    public async Task CategorySync_PriceOnlyPreservesRamVectors_AndQueryEmbeddingsNeverLeakDocumentRegistry()
    {
        using var testDb = new SqliteAuthTestDb();
        await using var db = testDb.CreateContext();

        var options = CreateOptions(dimensions: 8);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new AiKnowledgeCacheInvalidator();
        using var index = new InMemoryEmbeddingIndex(cache, options);
        var embedder = new SpyBatchEmbeddingService(dimensions: 8);
        var vectorStore = new KnowledgeVectorStoreService(db, options, index, invalidator, embedder);
        var categoryService = new CategoryService(db, invalidator, vectorStore);
        var gameService = new GameService(db, invalidator, vectorStore);

        // 1. Create Category + Published Game, then full Reindex so SQL has CategoryGuide + Game chunk
        var category = await categoryService.CreateAsync(new SaveCategoryRequest
        {
            Name = "Sci-Fi Horror",
            Slug = "sci-fi-horror",
            Description = "Khoa học viễn tưởng kinh dị",
            IsActive = true
        }, default);

        var createdGame = await gameService.CreateAsync(new SaveGameRequest
        {
            Title = "Orbital Drift",
            Slug = "orbital-drift",
            Description = "Khám phá trạm vũ trụ bỏ hoang đầy kịch tính.",
            Price = 120_000m,
            Currency = "VND",
            DiscountPercent = 0,
            CategoryIds = [category.Id],
            Media = []
        }, default);
        await gameService.UpdateStatusAsync(createdGame.Id, new UpdateGameStatusRequest { Status = GameStatus.Published }, default);

        var ingestion = new KnowledgeIngestionService(db, embedder, options, TimeProvider.System, new(), invalidator, index);
        await ingestion.ReindexAsync(default);

        Assert.NotNull(await db.AiKnowledgeChunks.AsNoTracking()
            .SingleOrDefaultAsync(row => row.SourceType == SourceTypeGuide && row.SourceId == CategoryGuideId));

        // 2. Price-only update MUST preserve RAM vector (0 eviction, 0 extra embedding calls) while invalidating snapshot cache
        var gameRowBeforePriceEdit = await db.AiKnowledgeChunks.AsNoTracking()
            .SingleAsync(row => row.SourceType == SourceTypeGame && row.SourceId == createdGame.Id);
        var gamePartKey = HybridKnowledgeRetrievalService.BuildPartKey(SourceTypeGame, createdGame.Id, 0);
        Assert.True(index.TryGetCachedEntry(gamePartKey, gameRowBeforePriceEdit.ContentHash, out _));

        var embedsBeforePriceEdit = embedder.DocumentItemsEmbedded;
        var cacheVersionBeforePriceEdit = invalidator.CurrentVersion;
        await gameService.UpdateAsync(createdGame.Id, new SaveGameRequest
        {
            Title = "Orbital Drift",
            Slug = "orbital-drift",
            Description = "Khám phá trạm vũ trụ bỏ hoang đầy kịch tính.",
            Price = 89_000m,
            Currency = "VND",
            DiscountPercent = 10,
            CategoryIds = [category.Id],
            Media = []
        }, default);

        Assert.True(invalidator.CurrentVersion > cacheVersionBeforePriceEdit);
        Assert.Equal(embedsBeforePriceEdit, embedder.DocumentItemsEmbedded);
        Assert.True(index.TryGetCachedEntry(gamePartKey, gameRowBeforePriceEdit.ContentHash, out _));

        // 3. CategoryService.UpdateAsync (rename) MUST purge stale CategoryGuide SQL row & re-sync affected Published game chunk!
        await categoryService.UpdateAsync(category.Id, new SaveCategoryRequest
        {
            Name = "Deep Space Survival",
            Slug = "sci-fi-horror",
            Description = "Sinh tồn không gian sâu",
            IsActive = true
        }, default);

        Assert.Null(await db.AiKnowledgeChunks.AsNoTracking()
            .SingleOrDefaultAsync(row => row.SourceType == SourceTypeGuide && row.SourceId == CategoryGuideId));
        var syncedGameRow = await db.AiKnowledgeChunks.AsNoTracking()
            .SingleAsync(row => row.SourceType == SourceTypeGame && row.SourceId == createdGame.Id);
        Assert.Contains("Deep Space Survival", syncedGameRow.Content);
        Assert.DoesNotContain("Sci-Fi Horror", syncedGameRow.Content);

        // 4. Query embeddings MUST NOT leak into InMemoryEmbeddingIndex.TrackedDocumentKeyCount
        var trackedBeforeQueries = index.TrackedDocumentKeyCount;
        var singleDoc = new[] { new IndexedDocument(gamePartKey, syncedGameRow.ContentHash, syncedGameRow.Content) };
        for (var q = 0; q < 50; q++)
            await index.SearchAsync($"unique user search query number {q}", singleDoc, embedder);

        Assert.Equal(trackedBeforeQueries, index.TrackedDocumentKeyCount);
    }

    private static byte[] EncodeVector(float[] values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    private sealed class SpyBatchEmbeddingService(int dimensions) : IEmbeddingService, ITextEmbeddingProvider
    {
        public int BatchCalls { get; private set; }
        public int DocumentItemsEmbedded { get; private set; }
        public List<int> BatchSizes { get; } = [];
        public int Transient429FailuresBeforeSuccess { get; set; }
        public int TransientFailuresThrown { get; private set; }

        public Task<float[][]> EmbedAsync(IReadOnlyList<string> input, EmbeddingTask task, CancellationToken cancellationToken)
        {
            if (task == EmbeddingTask.Document && TransientFailuresThrown < Transient429FailuresBeforeSuccess)
            {
                TransientFailuresThrown++;
                throw new AiException(429, "ai_provider_rate_limit", "Simulated transient 429");
            }

            if (task == EmbeddingTask.Document)
            {
                BatchCalls++;
                BatchSizes.Add(input.Count);
                DocumentItemsEmbedded += input.Count;
            }

            return Task.FromResult(input.Select(MakeVector).ToArray());
        }

        public Task<float[]?> GenerateEmbeddingAsync(string text, EmbeddingTask task = EmbeddingTask.Document, CancellationToken cancellationToken = default)
        {
            if (task == EmbeddingTask.Document)
                DocumentItemsEmbedded++;
            return Task.FromResult<float[]?>(MakeVector(text));
        }

        public async Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(
            IReadOnlyList<string> texts,
            EmbeddingTask task = EmbeddingTask.Document,
            CancellationToken cancellationToken = default)
        {
            var results = await EmbedAsync(texts, task, cancellationToken);
            return results.Select(v => (float[]?)v).ToArray();
        }

        private float[] MakeVector(string text)
        {
            var vec = new float[dimensions];
            vec[0] = 0.6f;
            vec[1] = 0.8f;
            return vec;
        }
    }

    private sealed class Failing503Completion : IChatCompletionService
    {
        public Task<ChatCompletion> CompleteAsync(
            string question,
            IReadOnlyList<KnowledgeContext> context,
            CancellationToken cancellationToken) =>
            throw new AiException(503, "ai_provider_unavailable", "Simulated 503 outage");
    }
}

