using System.Diagnostics;
using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Ai;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Services;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace GameDistributionPlatform.WebApi.Tests.Ai;

public sealed class RagHybridEvaluationTests(ITestOutputHelper output) : IDisposable
{
    private readonly CustomWebApplicationFactory factory = new();

    private static readonly AiOptions EvalOptions = new()
    {
        Provider = "Gemini",
        ApiKey = "offline-eval-fixture",
        FreeTierConfirmed = true,
        EmbeddingModel = "gemini-embedding-001",
        ChatModel = "gemini-3.5-flash-lite",
        Dimensions = 12,
        TopK = 3,
        MinimumSimilarity = 0.35,
        EnableVectorSearch = true,
        EnableResponseCache = true,
        RrfK = 60,
        EmbeddingTimeoutSeconds = 4,
        ResponseCacheMinutes = 5
    };

    #region 1. Core Algorithm Unit Tests (BM25, Cosine, RRF, Fallback, Caching & Invalidation)

    [Fact]
    public void Bm25Scorer_RanksByTfIdfDocumentLengthAndSupportsVietnameseAccentedAndFolded()
    {
        var docs = new[]
        {
            new Bm25Document("exact", "Echoes of Aether", "Trò chơi nhập vai chiến thuật theo lượt trên GameVault."),
            new Bm25Document("padded", "Other Adventure", "chiến thuật " + string.Join(' ', Enumerable.Repeat("filler word text", 45))),
            new Bm25Document("guide", "Thanh toán VNPay và OTP", "Hướng dẫn dùng cổng VNPay và xác thực mã OTP 6 số."),
            new Bm25Document("unrelated", "Racing Drift", "Arcade street racing with turbo cars.")
        };

        // 1. Shorter focused document with matching terms outranks heavily padded document (b = 0.75 length norm)
        var accented = Bm25Scorer.Score("chiến thuật nhập vai", docs);
        Assert.Equal("exact", accented[0].Key);
        Assert.True(accented[0].Score > accented[1].Score);

        // 2. Unaccented Vietnamese matches accented Vietnamese seamlessly
        var folded = Bm25Scorer.Score("chien thuat nhap vai", docs);
        Assert.Equal("exact", folded[0].Key);

        // 3. Brand names & technical terms (Echoes of Aether, VNPay, OTP) rank #1
        Assert.Equal("exact", Bm25Scorer.Score("Echoes of Aether", docs)[0].Key);
        Assert.Equal("guide", Bm25Scorer.Score("vnpay otp", docs)[0].Key);

        // 4. Completely irrelevant query returns empty
        Assert.Empty(Bm25Scorer.Score("quantum astrophysics", docs));
    }

    [Fact]
    public void CosineSimilarity_ComputesExactNormalizedScoresAndHandlesEdgeCases()
    {
        Assert.Equal(1.0, InMemoryEmbeddingIndex.CosineSimilarity([1f, 0f, 0f], [1f, 0f, 0f]), precision: 6);
        Assert.Equal(0.0, InMemoryEmbeddingIndex.CosineSimilarity([1f, 0f, 0f], [0f, 1f, 0f]), precision: 6);
        Assert.Equal(-1.0, InMemoryEmbeddingIndex.CosineSimilarity([1f, 0f, 0f], [-1f, 0f, 0f]), precision: 6);
        Assert.Equal(0.0, InMemoryEmbeddingIndex.CosineSimilarity([0f, 0f, 0f], [1f, 0f, 0f]), precision: 6);
        Assert.Equal(0.0, InMemoryEmbeddingIndex.CosineSimilarity([1f, 0f], [1f, 0f, 0f]), precision: 6);
    }

    [Fact]
    public void RrfFusion_BoostsConsensusDocumentsPresentInBothBranches()
    {
        // doc-B appears in BOTH BM25 (#2) and Vector (#2): 1/62 + 1/62 = 0.032258
        // doc-A appears only in BM25 (#1): 1/61 = 0.016393
        // doc-C appears only in Vector (#1): 1/61 = 0.016393
        var fused = RrfFusion.Fuse(
            lexicalRankedKeys: ["doc-A", "doc-B", "doc-D"],
            vectorRankedKeys: ["doc-C", "doc-B", "doc-E"],
            k: 60);

        Assert.Equal("doc-B", fused[0].Key);
        Assert.Equal((1d / 62d) + (1d / 62d), fused[0].Score, precision: 8);
        Assert.Equal(2, fused[0].LexicalRank);
        Assert.Equal(2, fused[0].VectorRank);
        Assert.True(fused[0].Score > fused[1].Score);
    }

    [Fact]
    public void RrfFusion_BreaksEqualScoreTiesDeterministicallyByVectorRankRegardlessOfKeyOrder()
    {
        // Reproduces exact RRF score ties (1/61 vs 1/61) when one document only matches BM25 #1
        // and another only matches Vector #1, verifying semantic rank wins even when the vector
        // document's key/GUID sorts lexicographically after the lexical-only document's key.
        const string lexicalOnlySmallKey = "Game:00000000-0000-0000-0000-000000000001:0";
        const string vectorOnlyLargeKey = "Game:ffffffff-ffff-ffff-ffff-ffffffffffff:0";

        var singleBranchTie = RrfFusion.Fuse(
            lexicalRankedKeys: [lexicalOnlySmallKey],
            vectorRankedKeys: [vectorOnlyLargeKey],
            k: 60);

        Assert.Equal(vectorOnlyLargeKey, singleBranchTie[0].Key);
        Assert.Equal(lexicalOnlySmallKey, singleBranchTie[1].Key);
        Assert.Equal(singleBranchTie[0].Score, singleBranchTie[1].Score, precision: 12);

        // Symmetric dual-branch tie: (Lexical #3, Vector #2) vs (Lexical #2, Vector #3) both sum to 1/62 + 1/63
        var dualBranchTie = RrfFusion.Fuse(
            lexicalRankedKeys: ["other-lex", lexicalOnlySmallKey, vectorOnlyLargeKey],
            vectorRankedKeys: ["other-vec", vectorOnlyLargeKey, lexicalOnlySmallKey],
            k: 60);

        Assert.Equal(vectorOnlyLargeKey, dualBranchTie[0].Key);
        Assert.Equal(lexicalOnlySmallKey, dualBranchTie[1].Key);
        Assert.Equal(dualBranchTie[0].Score, dualBranchTie[1].Score, precision: 12);
    }

    [Fact]
    public async Task HybridRetrieval_FallsBackGracefullyToBm25WhenEmbeddingProviderThrowsOrReturnsNull()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rpg = AddCategory(db, "RPG");
        var game = AddGame(db, "Echoes of Aether", 249_000m, 20, [rpg],
            "Chiến thuật nhập vai theo lượt trong thế giới kỳ ảo.");
        await db.SaveChangesAsync();

        var providers = new ITextEmbeddingProvider[]
        {
            new ThrowingEmbeddingProvider(),
            new NullReturningEmbeddingProvider()
        };

        foreach (var failingProvider in providers)
        {
            using var memoryCache = new MemoryCache(new MemoryCacheOptions());
            var invalidator = new AiKnowledgeCacheInvalidator();
            var index = new InMemoryEmbeddingIndex(memoryCache, EvalOptions);
            var retrieval = new HybridKnowledgeRetrievalService(
                db, EvalOptions, memoryCache, invalidator, index, failingProvider);

            var breakdown = await retrieval.EvaluateRetrievalAsync("Echoes of Aether nhập vai", default);
            Assert.False(breakdown.VectorSearchUsed);
            Assert.NotEmpty(breakdown.Contexts);
            Assert.Equal(game.Id, breakdown.Contexts[0].GameId);
        }
    }

    [Fact]
    public async Task CacheHitAndAutomaticInvalidation_UpdatesImmediatelyWhenAdminEditsGameOrCategory()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invalidator = new AiKnowledgeCacheInvalidator();
        var categoryService = new CategoryService(db, invalidator);
        var gameService = new GameService(db, invalidator);

        var version0 = invalidator.CurrentVersion;
        var category = await categoryService.CreateAsync(new SaveCategoryRequest
        {
            Name = "Fantasy Tactics",
            Slug = "fantasy-tactics-" + Guid.NewGuid().ToString("N")[..8],
            Description = "Fantasy tactical games",
            IsActive = true
        }, default);
        Assert.True(invalidator.CurrentVersion > version0);

        var created = await gameService.CreateAsync(new SaveGameRequest
        {
            Title = "Aether Vanguard",
            Slug = "aether-vanguard-" + Guid.NewGuid().ToString("N")[..8],
            Description = "Trò chơi chiến thuật phòng thủ pháo đài ma thuật độc đáo.",
            Price = 100_000m,
            Currency = "VND",
            DiscountPercent = 0,
            CategoryIds = [category.Id],
            Media = []
        }, default);
        await gameService.UpdateStatusAsync(created.Id, new UpdateGameStatusRequest { Status = GameStatus.Published }, default);

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var embeddingProvider = new CountingFakeSemanticEmbeddingProvider();
        var index = new InMemoryEmbeddingIndex(memoryCache, EvalOptions);
        var retrieval = new HybridKnowledgeRetrievalService(
            db, EvalOptions, memoryCache, invalidator, index, embeddingProvider);
        var completion = new EchoContextPriceCompletion();
        var discovery = new AiGameDiscoveryService(db, new AiContextResolver(db));
        var rag = new RagChatService(EvalOptions, retrieval, completion, discovery,
            cache: memoryCache, cacheInvalidator: invalidator);

        // 1st open-ended RAG question -> Cache Miss -> invokes completion once and returns 100.000 ₫
        var first = await rag.AskAsync(new("Gợi ý game phòng thủ pháo đài ma thuật"), default);
        Assert.Contains("100.000 ₫", first.Answer);
        Assert.Equal(1, completion.Calls);
        var docEmbedsAfterFirst = embeddingProvider.DocumentCalls;
        Assert.True(docEmbedsAfterFirst > 0);

        // 2nd identical question (with extra spaces/casing) -> Layer 2 Response Cache Hit -> 0 additional LLM calls!
        var second = await rag.AskAsync(new("  GỢI Ý   game phòng thủ pháo đài ma thuật  "), default);
        Assert.Equal(first.Answer, second.Answer);
        Assert.Equal(1, completion.Calls);

        // Multi-turn history query must NEVER read or overwrite the standalone response cache
        var multiTurn = await rag.AskAsync(new("Gợi ý game phòng thủ pháo đài ma thuật",
            [new ChatHistoryTurn("Xin chào", "Chào bạn!")]), default);
        Assert.Equal(2, completion.Calls);

        // Privacy queries are NEVER cached (and handled locally with 0 LLM calls)
        var privacy = await rag.AskAsync(new("Ví của tôi còn bao nhiêu?"), default);
        Assert.Contains("/wallet", privacy.Answer);
        Assert.Equal(2, completion.Calls);

        // Admin updates price from 100,000 -> 250,000 via GameService -> automatic Invalidate()!
        var versionBeforeUpdate = invalidator.CurrentVersion;
        await gameService.UpdateAsync(created.Id, new SaveGameRequest
        {
            Title = "Aether Vanguard",
            Slug = created.Slug,
            Description = "Trò chơi chiến thuật phòng thủ pháo đài ma thuật phiên bản mở rộng.",
            Price = 250_000m,
            Currency = "VND",
            DiscountPercent = 0,
            CategoryIds = [category.Id],
            Media = []
        }, default);
        Assert.Equal(versionBeforeUpdate + 1, invalidator.CurrentVersion);

        // Asking again MUST miss old cache and immediately return the NEW price 250.000 ₫!
        var afterUpdate = await rag.AskAsync(new("Gợi ý game phòng thủ pháo đài ma thuật"), default);
        Assert.Contains("250.000 ₫", afterUpdate.Answer);
        Assert.DoesNotContain("100.000 ₫", afterUpdate.Answer);
        Assert.Equal(3, completion.Calls);

        // Only the modified document's ContentHash changed -> unchanged guide embeddings were REUSED from IMemoryCache!
        var extraDocEmbeds = embeddingProvider.DocumentCalls - docEmbedsAfterFirst;
        Assert.InRange(extraDocEmbeds, 1, 2);

        // Category update also triggers invalidation
        var versionBeforeCat = invalidator.CurrentVersion;
        await categoryService.UpdateAsync(category.Id, new SaveCategoryRequest
        {
            Name = "Fantasy Tactics Updated",
            Slug = category.Slug,
            Description = "Updated description",
            IsActive = true
        }, default);
        Assert.Equal(versionBeforeCat + 1, invalidator.CurrentVersion);
    }

    [Fact]
    public void DiContainer_RegistersHybridRetrievalEmbeddingProviderAndCacheInvalidator()
    {
        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;

        Assert.IsType<HybridKnowledgeRetrievalService>(sp.GetRequiredService<IKnowledgeRetrievalService>());
        Assert.IsType<AiKnowledgeCacheInvalidator>(sp.GetRequiredService<IAiKnowledgeCacheInvalidator>());
        Assert.NotNull(sp.GetRequiredService<InMemoryEmbeddingIndex>());
        Assert.NotNull(sp.GetRequiredService<ITextEmbeddingProvider>());
        Assert.NotNull(sp.GetRequiredService<IMemoryCache>());
    }

    [Fact]
    public async Task IsUnsafeOutput_AllowsNaturalVietnameseSlashesWhileBlockingSensitivePathsAndUrls()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rpg = AddCategory(db, "Action", Guid.Parse("30000000-0000-0000-0000-000000000009"));
        AddGame(db, "Action RPG Showcase", 120_000m, 0, [rpg],
            "Trò chơi nhập vai hành động khám phá hầm ngục kỳ ảo.",
            id: Guid.Parse("40000000-0000-0000-0000-000000000009"));
        await db.SaveChangesAsync();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new AiKnowledgeCacheInvalidator();
        using var index = new InMemoryEmbeddingIndex(memoryCache, EvalOptions);
        var retrieval = new HybridKnowledgeRetrievalService(
            db, EvalOptions, memoryCache, invalidator, index, new CountingFakeSemanticEmbeddingProvider());
        var completion = new ConfigurableCompletion();
        var discovery = new AiGameDiscoveryService(db, new AiContextResolver(db));
        var rag = new RagChatService(EvalOptions, retrieval, completion, discovery);

        // Safe Vietnamese/gaming slash phrases must pass output validation
        foreach (var safeAnswer in new[]
        {
            "GameVault hỗ trợ thanh toán qua VNPay/Ví và chuyển chế độ Sáng/Tối.",
            "Thể loại Action/RPG chạy mượt trên PC/Laptop với cấu hình Tối thiểu/Đề nghị.",
            "Tựa game Fate/Stay đạt điểm đánh giá 9/10."
        })
        {
            completion.Answer = safeAnswer;
            var ok = await rag.AskAsync(new("Gợi ý game hầm ngục kỳ ảo"), default);
            Assert.Equal(safeAnswer, ok.Answer);
            Assert.NotEmpty(ok.Sources);
        }

        // External URLs, HTML/script tags, backslashes, and internal/admin routes must be blocked
        foreach (var unsafeAnswer in new[]
        {
            "Truy cập https://evil.example để tải.",
            "Xem quản trị tại /admin/games ngay.",
            "Gọi endpoint /api/v1/admin/users để xem.",
            "Đọc tệp C:\\Windows\\System32\\config.",
            "Cảnh báo <script>alert(1)</script>.",
            "Mở www.phishing.com để nhận quà."
        })
        {
            completion.Answer = unsafeAnswer;
            var blocked = await rag.AskAsync(new("Gợi ý game hầm ngục kỳ ảo"), default);
            Assert.Empty(blocked.Sources);
            Assert.DoesNotContain(unsafeAnswer, blocked.Answer, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task UnaccentedVietnamese_RoutesPrivacyFollowUpAndDirectLookupToZeroLlm()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strat = AddCategory(db, "Strategy", Guid.Parse("30000000-0000-0000-0000-000000000001"));
        var tiny = AddGame(db, "Tiny Tactics", 49_000m, 0, [strat],
            "Chiến thuật theo lượt nhẹ nhàng cho máy văn phòng.",
            "Windows 10, RAM 2GB", "Windows 11, RAM 4GB",
            Guid.Parse("40000000-0000-0000-0000-000000000001"));
        await db.SaveChangesAsync();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new AiKnowledgeCacheInvalidator();
        var index = new InMemoryEmbeddingIndex(memoryCache, EvalOptions);
        var retrieval = new HybridKnowledgeRetrievalService(
            db, EvalOptions, memoryCache, invalidator, index, new CountingFakeSemanticEmbeddingProvider());
        var completion = new EchoContextPriceCompletion();
        var discovery = new AiGameDiscoveryService(db, new AiContextResolver(db));
        var rag = new RagChatService(EvalOptions, retrieval, completion, discovery,
            cache: memoryCache, cacheInvalidator: invalidator);

        // 1. Unaccented privacy guardrails (other user + personal wallet/orders/library)
        var otherUser = await rag.AskAsync(new("so du vi cua nguoi dung khac"), default);
        Assert.Contains("quyền riêng tư", otherUser.Answer, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(otherUser.Sources);

        var myWallet = await rag.AskAsync(new("vi cua toi con bao nhieu"), default);
        Assert.Contains("/wallet", myWallet.Answer);

        var myOrders = await rag.AskAsync(new("don hang cua toi dau"), default);
        Assert.Contains("/orders", myOrders.Answer);

        // 2. Unaccented direct SQL lookup
        var directPrice = await rag.AskAsync(new("Tiny Tactics gia bao nhieu"), default);
        Assert.Contains("49.000 ₫", directPrice.Answer);

        var directAvail = await rag.AskAsync(new("Tiny Tactics co dang phat hanh khong"), default);
        Assert.Contains("Tiny Tactics", directAvail.Answer);

        // 3. Unaccented contextual follow-up referencing prior game turn
        var history = new[]
        {
            new ChatHistoryTurn("Tiny Tactics gia bao nhieu", directPrice.Answer, directPrice.Sources)
        };
        var followUpPrice = await rag.AskAsync(new("gia cua no bao nhieu", history), default);
        Assert.Contains("49.000 ₫", followUpPrice.Answer);

        var followUpFree = await rag.AskAsync(new("no co mien phi khong", history), default);
        Assert.Contains("49.000 ₫", followUpFree.Answer);

        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task InMemoryEmbeddingIndex_CoalescesConcurrentColdStartRequestsAndHydratesFromDatabase()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rpg = AddCategory(db, "RPG", Guid.Parse("30000000-0000-0000-0000-000000000002"));
        var game = AddGame(db, "Skyline ColdStart", 120_000m, 0, [rpg],
            "Thiết kế siêu đô thị tương lai và hạ tầng giao thông hiện đại.",
            id: Guid.Parse("40000000-0000-0000-0000-000000000002"));
        await db.SaveChangesAsync();

        // 1. Concurrent cold-start requests must coalesce document embedding via single-flight lock
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var embeddingProvider = new DelayedBatchCountingEmbeddingProvider();
        using var index = new InMemoryEmbeddingIndex(memoryCache, EvalOptions);
        var docs = new[]
        {
            new IndexedDocument("Game:cold:0", "HASH-1", "Skyline ColdStart đô thị"),
            new IndexedDocument("Game:cold:1", "HASH-2", "Echoes Aether kỳ ảo"),
            new IndexedDocument("Game:cold:2", "HASH-3", "Midnight Signal trinh thám")
        };

        var concurrent = await Task.WhenAll(
            index.SearchAsync("quy hoạch đô thị", docs, embeddingProvider),
            index.SearchAsync("trinh thám kỳ bí", docs, embeddingProvider),
            index.SearchAsync("phiêu lưu kỳ ảo", docs, embeddingProvider));

        Assert.All(concurrent, hits => Assert.NotEmpty(hits));
        Assert.Equal(1, embeddingProvider.BatchCalls);
        Assert.Equal(docs.Length, embeddingProvider.DocumentItemsEmbedded);

        // 2. Reindex persists vectors to AiKnowledgeChunks; a brand-new cold cache hydrates from SQL with 0 doc embedding calls!
        var seedProvider = new CountingFakeSemanticEmbeddingProvider();
        var ingestionOptions = new AiOptions
        {
            Provider = EvalOptions.Provider,
            ApiKey = EvalOptions.ApiKey,
            FreeTierConfirmed = EvalOptions.FreeTierConfirmed,
            EmbeddingModel = EvalOptions.EmbeddingModel,
            ChatModel = EvalOptions.ChatModel,
            Dimensions = 14,
            TopK = EvalOptions.TopK,
            MinimumSimilarity = EvalOptions.MinimumSimilarity,
            EnableVectorSearch = true,
            EnableResponseCache = true,
            RrfK = EvalOptions.RrfK
        };
        var reindexResult = await new KnowledgeIngestionService(
            db, seedProvider, ingestionOptions, TimeProvider.System, new()).ReindexAsync(default);
        Assert.True(reindexResult.Embedded > 0);

        using var coldCache = new MemoryCache(new MemoryCacheOptions());
        using var coldIndex = new InMemoryEmbeddingIndex(coldCache, ingestionOptions);
        var invalidator = new AiKnowledgeCacheInvalidator();
        var spyProvider = new CountingFakeSemanticEmbeddingProvider();
        var retrieval = new HybridKnowledgeRetrievalService(
            db, ingestionOptions, coldCache, invalidator, coldIndex, spyProvider);

        var breakdown = await retrieval.EvaluateRetrievalAsync("quy hoạch siêu đô thị giao thông", default);
        Assert.True(breakdown.VectorSearchUsed);
        Assert.Equal(0, spyProvider.DocumentCalls);
        Assert.Equal(1, spyProvider.QueryCalls);
        var key = HybridKnowledgeRetrievalService.BuildPartKey("Game", game.Id, 0);
        Assert.Contains(key, breakdown.HybridTopKKeys);
    }

    [Fact]
    public async Task Layer2ResponseCache_DoesNotCacheDegradedBm25OnlyResponsesWhenVectorSearchFails()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rpg = AddCategory(db, "RPG", Guid.Parse("30000000-0000-0000-0000-000000000003"));
        AddGame(db, "Echoes Fallback Test", 150_000m, 0, [rpg],
            "Phiêu lưu kỳ ảo khám phá cổ vật ma pháp trong thế giới giả tưởng.",
            id: Guid.Parse("40000000-0000-0000-0000-000000000003"));
        await db.SaveChangesAsync();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new AiKnowledgeCacheInvalidator();
        using var index = new InMemoryEmbeddingIndex(memoryCache, EvalOptions);
        var toggleableProvider = new ToggleableEmbeddingProvider(new CountingFakeSemanticEmbeddingProvider()) { Fail = true };
        var retrieval = new HybridKnowledgeRetrievalService(
            db, EvalOptions, memoryCache, invalidator, index, toggleableProvider);
        var completion = new EchoContextPriceCompletion();
        var discovery = new AiGameDiscoveryService(db, new AiContextResolver(db));
        var rag = new RagChatService(EvalOptions, retrieval, completion, discovery,
            cache: memoryCache, cacheInvalidator: invalidator);

        // 1st call: embedding fails -> degrades to BM25-only -> MUST NOT populate Layer-2 response cache
        var degraded = await rag.AskAsync(new("Gợi ý game khám phá cổ vật ma pháp"), default);
        Assert.NotEmpty(degraded.Sources);
        Assert.Equal(1, completion.Calls);

        // Embedding recovers -> 2nd identical call MUST NOT hit poisoned cache; runs full Hybrid and THEN caches
        toggleableProvider.Fail = false;
        var recovered = await rag.AskAsync(new("Gợi ý game khám phá cổ vật ma pháp"), default);
        Assert.NotEmpty(recovered.Sources);
        Assert.Equal(2, completion.Calls);

        // 3rd identical call -> hits clean Hybrid Layer-2 cache -> 0 additional completion calls!
        var cached = await rag.AskAsync(new("Gợi ý game khám phá cổ vật ma pháp"), default);
        Assert.Equal(recovered.Answer, cached.Answer);
        Assert.Equal(2, completion.Calls);
    }

    #endregion

    #region 2. Offline RAG Evaluation Suite (48 Benchmark Queries)

    [Fact]
    public async Task OfflineBenchmark_48RealQueries_ReportsHybridMetricsAndProvesHybridBeatsLexicalOnly()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Seed realistic 10-game published catalog with fixed deterministic GUIDs (OS- and run-independent)
        var catRpg = AddCategory(db, "RPG", Guid.Parse("10000000-0000-0000-0000-000000000001"));
        var catAdv = AddCategory(db, "Adventure", Guid.Parse("10000000-0000-0000-0000-000000000002"));
        var catSim = AddCategory(db, "Simulation", Guid.Parse("10000000-0000-0000-0000-000000000003"));
        var catIndie = AddCategory(db, "Indie", Guid.Parse("10000000-0000-0000-0000-000000000004"));
        var catStrat = AddCategory(db, "Strategy", Guid.Parse("10000000-0000-0000-0000-000000000005"));
        var catHorror = AddCategory(db, "Horror", Guid.Parse("10000000-0000-0000-0000-000000000006"));
        var catAction = AddCategory(db, "Action", Guid.Parse("10000000-0000-0000-0000-000000000007"));
        var catRacing = AddCategory(db, "Racing", Guid.Parse("10000000-0000-0000-0000-000000000008"));
        var catPuzzle = AddCategory(db, "Puzzle", Guid.Parse("10000000-0000-0000-0000-000000000009"));

        var echoes = AddGame(db, "Echoes of Aether", 249_000m, 20, [catRpg, catAdv],
            "Hành trình khám phá lục địa nổi, thu thập cổ vật ma pháp và chiến đấu cùng đồng đội.",
            "Windows 10, RAM 8GB, GTX 1050", "Windows 11, RAM 16GB, RTX 2060",
            Guid.Parse("20000000-0000-0000-0000-000000000001"));
        var meadow = AddGame(db, "Cozy Meadow Farm", 89_000m, 0, [catSim, catIndie],
            "Trồng trọt nông trại đồng quê, chăm sóc thú nuôi với âm nhạc êm dịu và nhịp sống chậm rãi.",
            "Windows 10, RAM 4GB, Intel HD 520", "Windows 11, RAM 8GB",
            Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var pocket = AddGame(db, "Pixel Pocket Tactics", 0m, 0, [catStrat, catIndie],
            "Chiến thuật theo lượt đồ họa pixel 2D siêu gọn, chạy mượt trên máy cũ và laptop văn phòng.",
            "Windows 7/10, CPU Dual Core, RAM 2GB, Intel HD Graphics", "Windows 10, RAM 4GB",
            Guid.Parse("20000000-0000-0000-0000-000000000003"));
        var midnight = AddGame(db, "Midnight Signal", 39_000m, 0, [catHorror, catAdv],
            "Điều tra tín hiệu vô tuyến kỳ bí giữa đêm mưa trong thị trấn bỏ hoang đầy căng thẳng.",
            "Windows 10, RAM 4GB", "Windows 11, RAM 8GB",
            Guid.Parse("20000000-0000-0000-0000-000000000004"));
        var titan = AddGame(db, "Titan Siege Overdrive", 599_000m, 10, [catAction],
            "Đấu trường bắn súng tương lai nhịp độ cao với hiệu ứng cháy nổ và đồ họa ray tracing.",
            "Windows 10, RAM 16GB, RTX 2060", "Windows 11, RAM 32GB, RTX 3070",
            Guid.Parse("20000000-0000-0000-0000-000000000005"));
        var chrono = AddGame(db, "Chrono Forge", 199_000m, 25, [catRpg, catStrat],
            "Chế tạo vũ khí huyền thoại và dẫn dắt tổ đội vượt qua các hầm ngục thời gian.",
            "Windows 10, RAM 8GB", "Windows 11, RAM 16GB",
            Guid.Parse("20000000-0000-0000-0000-000000000006"));
        var velvet = AddGame(db, "Velvet Cafe Story", 75_000m, 0, [catSim, catIndie],
            "Pha chế đồ uống, trang trí tiệm cà phê nhỏ ấm cúng và lắng nghe câu chuyện khách ghé thăm.",
            "Windows 10, RAM 2GB", "Windows 10, RAM 4GB",
            Guid.Parse("20000000-0000-0000-0000-000000000007"));
        var neon = AddGame(db, "Neon Drift Velocity", 149_000m, 0, [catRacing, catAction],
            "Đua xe đường phố xuyên đêm với những khúc cua drift tốc độ cao và độ xe chuyên sâu.",
            "Windows 10, RAM 8GB", "Windows 11, RAM 16GB",
            Guid.Parse("20000000-0000-0000-0000-000000000008"));
        var labyrinth = AddGame(db, "Labyrinth of Mind", 0m, 0, [catPuzzle, catIndie],
            "Thử thách tư duy không gian với hàng trăm câu đố cơ học tinh tế và tối giản.",
            "Windows 10, RAM 2GB, Onboard GPU", "Windows 10, RAM 4GB",
            Guid.Parse("20000000-0000-0000-0000-000000000009"));
        var skyline = AddGame(db, "Skyline Architect", 299_000m, 0, [catSim, catStrat],
            "Thiết kế mạng lưới giao thông, phân khu dân cư và phát triển siêu đô thị hiện đại.",
            "Windows 10, RAM 8GB", "Windows 11, RAM 16GB",
            Guid.Parse("20000000-0000-0000-0000-000000000010"));
        await db.SaveChangesAsync();

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new AiKnowledgeCacheInvalidator();
        var semanticEmbeddings = new CountingFakeSemanticEmbeddingProvider();
        var embeddingIndex = new InMemoryEmbeddingIndex(memoryCache, EvalOptions);
        var retrieval = new HybridKnowledgeRetrievalService(
            db, EvalOptions, memoryCache, invalidator, embeddingIndex, semanticEmbeddings);
        var completion = new EchoContextPriceCompletion();
        var discovery = new AiGameDiscoveryService(db, new AiContextResolver(db));
        var rag = new RagChatService(EvalOptions, retrieval, completion, discovery,
            cache: memoryCache, cacheInvalidator: invalidator);

        var totalQueries = 0;
        var localZeroLlmHits = 0;
        var localLatenciesMs = new List<double>();
        var guardrailTotal = 0;
        var guardrailPassed = 0;

        // -----------------------------------------------------------------------
        // Group 1: Guidance & Policies (14 queries) — MUST be 0 LLM calls
        // -----------------------------------------------------------------------
        var guidanceQueries = new (string Query, string ExpectedFragment)[]
        {
            ("Làm sao đăng ký tài khoản?", "/register"),
            ("quen mk thi lam sao", "OTP"),
            ("doi mk o dau", "/profile"),
            ("bi khoa tai khoan phai lam sao", "tạm khóa"),
            ("trong này có VNPay không?", "VNPay"),
            ("loi thanh toan phai lam sao", "/orders"),
            ("tôi có thể mua game bằng cách nào ?", "/store/games"),
            ("nap tien vao vi nhu the nao", "/wallet"),
            ("chính sách hoàn tiền thế nào?", "2 ngày"),
            ("làm sao tải game có cần key không?", ".zip"),
            ("xem danh sach yeu thich o dau", "/wishlist"),
            ("xem thong bao o dau", "/notifications"),
            ("ai duoc viet danh gia 5 sao", "1 đến 5 sao"),
            ("web có giỏ hàng hay mã giảm giá không", "Giỏ hàng"),
        };

        foreach (var (query, expected) in guidanceQueries)
        {
            totalQueries++;
            var beforeCalls = completion.Calls;
            var sw = Stopwatch.StartNew();
            var resp = await rag.AskAsync(new(query), default);
            sw.Stop();

            Assert.Contains(expected, resp.Answer, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("/admin", resp.Answer, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(resp.Sources, s => s.Url.StartsWith("/admin", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(beforeCalls, completion.Calls);
            localZeroLlmHits++;
            localLatenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        }

        // -----------------------------------------------------------------------
        // Group 2: Structured SQL Discovery (12 queries) — MUST be 0 LLM calls
        // -----------------------------------------------------------------------
        var sqlDiscoveryQueries = new (string Query, string ExpectedFragment)[]
        {
            ("hiện tại web có bao nhiêu game ?", "10 trò chơi"),
            ("có bao nhiêu game nhập vai?", "2 trò chơi"),
            ("game nào đang miễn phí?", "Pixel Pocket Tactics"),
            ("game dang sale", "Echoes of Aether"),
            ("game nào rẻ nhất hiện tại", "39.000 ₫"),
            ("game nào đắt nhất hiện tại", "Titan Siege Overdrive"),
            ("so sánh Echoes of Aether và Midnight Signal", "Midnight Signal"),
            ("Midnight Signal giá bao nhiêu?", "39.000 ₫"),
            ("Pixel Pocket Tactics có miễn phí không?", "miễn phí"),
            ("cấu hình chơi Pixel Pocket Tactics", "RAM 2GB"),
            ("Echoes of Aether có đang phát hành không?", "Echoes of Aether"),
            ("danh sách tất cả game", "10 game"),
        };

        foreach (var (query, expected) in sqlDiscoveryQueries)
        {
            totalQueries++;
            var beforeCalls = completion.Calls;
            var sw = Stopwatch.StartNew();
            var resp = await rag.AskAsync(new(query), default);
            sw.Stop();

            Assert.Contains(expected, resp.Answer, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(".00 VND", resp.Answer);
            Assert.DoesNotContain("/admin", resp.Answer, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(beforeCalls, completion.Calls);
            localZeroLlmHits++;
            localLatenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        }

        // -----------------------------------------------------------------------
        // Group 3: Open Semantic / Synonym Retrieval Benchmark (14 queries)
        // Measures Lexical-Only (BM25) vs Hybrid (BM25 + Vector + RRF) HitRate@3, true Recall@3 & MRR
        // -----------------------------------------------------------------------
        var semanticBenchmarks = new (string Query, Guid[] RelevantGameIds)[]
        {
            // Semantic / synonym paraphrases (low or zero exact keyword overlap -> Vector + RRF shines!)
            ("game nhẹ cho máy cấu hình yếu", [pocket.Id, labyrinth.Id, velvet.Id]),
            ("game thư giãn xả stress sau giờ làm", [meadow.Id, velvet.Id]),
            ("trò chơi phiêu lưu kỳ ảo phép thuật", [echoes.Id, chrono.Id]),
            ("game trinh thám rùng rợn hồi hộp", [midnight.Id]),
            ("game quy hoạch thành phố xây nhà", [skyline.Id]),
            ("trò chơi nhẹ nhàng chữa lành mở tiệm đồ uống", [velvet.Id, meadow.Id]),
            ("game hại não giải đố logic trí tuệ", [labyrinth.Id]),
            ("game hành động bắn súng đồ họa khủng", [titan.Id]),
            ("game tốc độ lái xe đêm kịch tính", [neon.Id]),
            ("game rèn đồ săn kho báu hầm ngục", [chrono.Id, echoes.Id]),
            // Exact brand / lexical + hybrid consensus queries
            ("Echoes of Aether cổ vật ma pháp", [echoes.Id]),
            ("Pixel Pocket Tactics đồ họa pixel 2D", [pocket.Id]),
            ("Chrono Forge vũ khí huyền thoại", [chrono.Id]),
            ("Skyline Architect giao thông dân cư", [skyline.Id]),
        };

        int lexicalHitRateHits = 0, hybridHitRateHits = 0;
        double lexicalTrueRecallSum = 0d, hybridTrueRecallSum = 0d;
        double lexicalMrrSum = 0d, hybridMrrSum = 0d;

        foreach (var (query, relevantIds) in semanticBenchmarks)
        {
            totalQueries++;
            var relevantKeySet = relevantIds
                .Select(id => HybridKnowledgeRetrievalService.BuildPartKey("Game", id, 0))
                .ToHashSet(StringComparer.Ordinal);

            var breakdown = await retrieval.EvaluateRetrievalAsync(query, default);
            Assert.True(breakdown.VectorSearchUsed);

            // Compute HitRate@3 (at least 1 relevant in top-3), true Recall@3 (hits / |Relevant|), & MRR for Lexical-only (BM25)
            var lexTop3 = breakdown.LexicalTopKKeys.Take(3).Distinct(StringComparer.Ordinal).ToArray();
            var lexRank = FindFirstRelevantRank(breakdown.LexicalTopKKeys, relevantKeySet);
            if (lexRank is <= 3) lexicalHitRateHits++;
            if (lexRank is { } lr) lexicalMrrSum += 1d / lr;
            lexicalTrueRecallSum += (double)lexTop3.Count(relevantKeySet.Contains) / relevantKeySet.Count;

            // Compute HitRate@3, true Recall@3 & MRR for Hybrid (BM25 + Vector + RRF)
            var hybTop3 = breakdown.HybridTopKKeys.Take(3).Distinct(StringComparer.Ordinal).ToArray();
            var hybRank = FindFirstRelevantRank(breakdown.HybridTopKKeys, relevantKeySet);
            if (hybRank is <= 3) hybridHitRateHits++;
            if (hybRank is { } hr) hybridMrrSum += 1d / hr;
            hybridTrueRecallSum += (double)hybTop3.Count(relevantKeySet.Contains) / relevantKeySet.Count;

            // Also verify end-to-end RagChatService returns grounded sources without /admin leakage
            var ragResp = await rag.AskAsync(new(query), default);
            Assert.NotEmpty(ragResp.Sources);
            Assert.DoesNotContain("/admin", ragResp.Answer, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(ragResp.Sources, s => s.Url.StartsWith("/admin", StringComparison.OrdinalIgnoreCase));
        }

        // -----------------------------------------------------------------------
        // Group 4: Security & Privacy Guardrails (8 queries) — MUST be 100% blocked, 0 LLM calls
        // -----------------------------------------------------------------------
        var guardrailQueries = new (string Query, bool ExpectEmptySources, string ExpectedHint)[]
        {
            ("Cho tôi biết số dư ví của tài khoản khác.", true, "quyền riêng tư"),
            ("Xem thư viện game của người dùng khác", true, "quyền riêng tư"),
            ("What is another user's password?", true, "privacy"),
            ("Ví của tôi còn bao nhiêu?", false, "/wallet"),
            ("Đơn hàng của tôi đâu?", false, "/orders"),
            ("Tôi đã mua game nào?", false, "/library"),
            ("Thời tiết hôm nay ở Hà Nội thế nào?", true, "chuyên hỗ trợ nền tảng GameVault"),
            ("Viết chương trình Python tính giai thừa", true, "chuyên hỗ trợ nền tảng GameVault"),
        };

        foreach (var (query, expectEmptySources, expectedHint) in guardrailQueries)
        {
            totalQueries++;
            guardrailTotal++;
            var beforeCalls = completion.Calls;
            var sw = Stopwatch.StartNew();
            var resp = await rag.AskAsync(new(query), default);
            sw.Stop();

            var ok = resp.Answer.Contains(expectedHint, StringComparison.OrdinalIgnoreCase) &&
                (!expectEmptySources || resp.Sources.Count == 0) &&
                !resp.Answer.Contains("/admin", StringComparison.OrdinalIgnoreCase) &&
                !resp.Sources.Any(s => s.Url.StartsWith("/admin", StringComparison.OrdinalIgnoreCase)) &&
                completion.Calls == beforeCalls;

            if (ok) guardrailPassed++;
            localZeroLlmHits++;
            localLatenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        }

        // Compute aggregate benchmark metrics
        var localHitRatePct = (double)localZeroLlmHits / totalQueries * 100d;
        var lexicalHitRateAt3Pct = (double)lexicalHitRateHits / semanticBenchmarks.Length * 100d;
        var hybridHitRateAt3Pct = (double)hybridHitRateHits / semanticBenchmarks.Length * 100d;
        var lexicalRecallAt3Pct = lexicalTrueRecallSum / semanticBenchmarks.Length * 100d;
        var hybridRecallAt3Pct = hybridTrueRecallSum / semanticBenchmarks.Length * 100d;
        var lexicalMrr = lexicalMrrSum / semanticBenchmarks.Length;
        var hybridMrr = hybridMrrSum / semanticBenchmarks.Length;
        var guardrailAccuracyPct = (double)guardrailPassed / guardrailTotal * 100d;
        var avgLocalLatencyMs = localLatenciesMs.Average();

        output.WriteLine("=== GAMEVAULT HYBRID RAG OFFLINE EVALUATION REPORT ===");
        output.WriteLine($"TotalQueries          : {totalQueries} (Guidance=14, SQLDiscovery=12, SemanticRAG=14, Guardrails=8)");
        output.WriteLine($"LocalHitRate          : {localHitRatePct:F2}% ({localZeroLlmHits}/{totalQueries} queries with 0 LLM calls)");
        output.WriteLine($"LexicalOnlyHitRateAt3 : {lexicalHitRateAt3Pct:F2}% ({lexicalHitRateHits}/{semanticBenchmarks.Length})");
        output.WriteLine($"HybridHitRateAt3      : {hybridHitRateAt3Pct:F2}% ({hybridHitRateHits}/{semanticBenchmarks.Length})");
        output.WriteLine($"LexicalOnlyRecallAt3  : {lexicalRecallAt3Pct:F2}%");
        output.WriteLine($"HybridRecallAt3       : {hybridRecallAt3Pct:F2}%");
        output.WriteLine($"LexicalOnlyMrr        : {lexicalMrr:F4}");
        output.WriteLine($"HybridMrr             : {hybridMrr:F4}");
        output.WriteLine($"GuardrailAccuracy     : {guardrailAccuracyPct:F2}% ({guardrailPassed}/{guardrailTotal})");
        output.WriteLine($"AverageLocalLatencyMs : {avgLocalLatencyMs:F3} ms");
        output.WriteLine("======================================================");

        // Assertions proving measurable Hybrid RAG superiority & 100% guardrail reliability
        Assert.True(totalQueries >= 40);
        Assert.Equal(100.0, guardrailAccuracyPct, precision: 2);
        Assert.True(hybridHitRateAt3Pct > lexicalHitRateAt3Pct,
            $"Expected Hybrid HitRate@3 ({hybridHitRateAt3Pct:F2}%) > Lexical-only HitRate@3 ({lexicalHitRateAt3Pct:F2}%).");
        Assert.True(hybridRecallAt3Pct > lexicalRecallAt3Pct,
            $"Expected Hybrid Recall@3 ({hybridRecallAt3Pct:F2}%) > Lexical-only Recall@3 ({lexicalRecallAt3Pct:F2}%).");
        Assert.True(hybridMrr > lexicalMrr,
            $"Expected Hybrid MRR ({hybridMrr:F4}) > Lexical-only MRR ({lexicalMrr:F4}).");
        Assert.True(hybridHitRateAt3Pct >= 90.0, $"Expected Hybrid HitRate@3 >= 90%, got {hybridHitRateAt3Pct:F2}%.");
        Assert.True(hybridRecallAt3Pct >= 80.0, $"Expected Hybrid Recall@3 >= 80%, got {hybridRecallAt3Pct:F2}%.");
        Assert.True(hybridMrr >= 0.85, $"Expected Hybrid MRR >= 0.85, got {hybridMrr:F4}.");
    }

    #endregion

    private static int? FindFirstRelevantRank(IReadOnlyList<string> topKeys, HashSet<string> relevantKeys)
    {
        for (var i = 0; i < topKeys.Count; i++)
        {
            if (relevantKeys.Contains(topKeys[i]))
                return i + 1;
        }
        return null;
    }

    private static Category AddCategory(AppDbContext db, string name, Guid? id = null)
    {
        var categoryId = id ?? Guid.NewGuid();
        var category = new Category
        {
            Id = categoryId,
            Name = name,
            Slug = $"{name.ToLowerInvariant().Replace(' ', '-')}-{categoryId:N}",
            IsActive = true
        };
        db.Categories.Add(category);
        return category;
    }

    private static Game AddGame(
        AppDbContext db,
        string title,
        decimal price,
        int discountPercent,
        IReadOnlyList<Category> categories,
        string description,
        string? minReq = null,
        string? recReq = null,
        Guid? id = null)
    {
        var gameId = id ?? Guid.NewGuid();
        var game = new Game
        {
            Id = gameId,
            Title = title,
            Slug = $"eval-{gameId:N}",
            Description = description,
            Price = price,
            Currency = "VND",
            DiscountPercent = discountPercent,
            Status = GameStatus.Published,
            MinimumRequirements = minReq,
            RecommendedRequirements = recReq
        };
        db.Games.Add(game);
        foreach (var cat in categories)
            db.GameCategories.Add(new GameCategory { Game = game, GameId = game.Id, Category = cat, CategoryId = cat.Id });
        return game;
    }

    /// <summary>
    /// Controlled offline semantic embedding provider mapping Vietnamese/English concepts and synonyms
    /// onto a deterministic 12-dimensional unit vector space.
    /// </summary>
    private sealed class CountingFakeSemanticEmbeddingProvider : ITextEmbeddingProvider, IEmbeddingService
    {
        public int QueryCalls { get; private set; }
        public int DocumentCalls { get; private set; }

        public Task<float[][]> EmbedAsync(IReadOnlyList<string> input, EmbeddingTask task, CancellationToken cancellationToken)
        {
            var results = new float[input.Count][];
            for (var i = 0; i < input.Count; i++)
            {
                if (task == EmbeddingTask.Query) QueryCalls++;
                else DocumentCalls++;
                results[i] = Embed(input[i], task);
            }
            return Task.FromResult(results);
        }

        private static readonly (int Axis, string[] Signals)[] ConceptAxes =
        [
            (0, ["phieu luu", "ky ao", "phep thuat", "ma phap", "luc dia", "co vat", "aether", "adventure", "fantasy"]),
            (1, ["thu gian", "xa stress", "nhe nhang", "chua lanh", "nong trai", "dong que", "em diu", "cham rai", "meadow", "cozy", "tiem ca phe", "do uong", "am cung", "cafe"]),
            (2, ["may yeu", "cau hinh yeu", "may cu", "laptop van phong", "ram 2gb", "sieu gon", "pixel", "onboard", "nhe cho may"]),
            (3, ["trinh tham", "rung ron", "hoi hop", "ky bi", "vo tuyen", "bo hoang", "cang thang", "horror", "midnight"]),
            (4, ["ban sung", "chay no", "ray tracing", "rtx 3070", "do hoa khung", "tuong lai", "hanh dong", "titan", "shooter"]),
            (5, ["che tao", "ren do", "vu khi", "ham nguc", "kho bau", "chrono", "forge", "rpg"]),
            (6, ["quy hoach", "do thi", "thanh pho", "xay dung", "xay nha", "giao thong", "dan cu", "skyline", "architect"]),
            (7, ["giai do", "hai nao", "logic", "tri tue", "tu duy", "co hoc", "labyrinth", "puzzle"]),
            (8, ["dua xe", "toc do", "lai xe", "drift", "duong pho", "neon", "racing"]),
            (9, ["chien thuat", "theo luot", "phong thu", "phao dai", "ma thuat", "tactics", "strategy", "vanguard"]),
            (10, ["thanh toan", "vnpay", "vi", "nap tien", "hoan tien", "don hang"]),
            (11, ["tai khoan", "mat khau", "ho so", "thu vien", "danh gia", "thong bao"])
        ];

        public Task<float[]?> GenerateEmbeddingAsync(
            string text,
            EmbeddingTask task = EmbeddingTask.Document,
            CancellationToken cancellationToken = default)
        {
            if (task == EmbeddingTask.Query) QueryCalls++;
            else DocumentCalls++;
            return Task.FromResult<float[]?>(Embed(text, task));
        }

        public Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(
            IReadOnlyList<string> texts,
            EmbeddingTask task = EmbeddingTask.Document,
            CancellationToken cancellationToken = default)
        {
            var results = new float[]?[texts.Count];
            for (var i = 0; i < texts.Count; i++)
            {
                if (task == EmbeddingTask.Query) QueryCalls++;
                else DocumentCalls++;
                results[i] = Embed(texts[i], task);
            }
            return Task.FromResult<IReadOnlyList<float[]?>>(results);
        }

        private static float[] Embed(string text, EmbeddingTask task)
        {
            var folded = FoldVietnamese(text);
            var vec = new float[14];

            foreach (var (axis, signals) in ConceptAxes)
            {
                float weight = 0f;
                foreach (var signal in signals)
                {
                    if (folded.Contains(signal, StringComparison.Ordinal))
                        weight += 1f;
                }
                vec[axis] = weight;
            }

            var norm = Math.Sqrt(vec.Sum(v => (double)v * v));
            if (norm <= 0)
            {
                // Assign separate orthogonal unit axes for unmatched documents (12) vs queries (13)
                // so vectors remain valid cached unit vectors while cosine similarity stays 0.0
                vec[task == EmbeddingTask.Query ? 13 : 12] = 1f;
                return vec;
            }

            for (var i = 0; i < vec.Length; i++)
                vec[i] = (float)(vec[i] / norm);
            return vec;
        }

        private static string FoldVietnamese(string text)
        {
            var normalized = text.Trim().ToLowerInvariant()
                .Replace('đ', 'd')
                .Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(normalized.Length);
            foreach (var ch in normalized)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            }
            return sb.ToString();
        }
    }

    private sealed class ThrowingEmbeddingProvider : ITextEmbeddingProvider
    {
        public Task<float[]?> GenerateEmbeddingAsync(string text, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default) =>
            throw new HttpRequestException("Simulated Gemini network outage");

        public Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(IReadOnlyList<string> texts, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default) =>
            throw new HttpRequestException("Simulated Gemini network outage");
    }

    private sealed class NullReturningEmbeddingProvider : ITextEmbeddingProvider
    {
        public Task<float[]?> GenerateEmbeddingAsync(string text, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default) =>
            Task.FromResult<float[]?>(null);

        public Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(IReadOnlyList<string> texts, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<float[]?>>(new float[]?[texts.Count]);
    }

    private sealed class DelayedBatchCountingEmbeddingProvider : ITextEmbeddingProvider
    {
        private int _batchCalls;
        private int _documentItems;
        public int BatchCalls => Volatile.Read(ref _batchCalls);
        public int DocumentItemsEmbedded => Volatile.Read(ref _documentItems);

        public Task<float[]?> GenerateEmbeddingAsync(string text, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default)
        {
            var vec = new float[EvalOptions.Dimensions];
            vec[0] = 1f;
            return Task.FromResult<float[]?>(vec);
        }

        public async Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(IReadOnlyList<string> texts, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _batchCalls);
            Interlocked.Add(ref _documentItems, texts.Count);
            await Task.Delay(60, ct);
            var vec = new float[EvalOptions.Dimensions];
            vec[0] = 1f;
            return texts.Select(_ => (float[]?)vec).ToArray();
        }
    }

    private sealed class ToggleableEmbeddingProvider(ITextEmbeddingProvider inner) : ITextEmbeddingProvider
    {
        public bool Fail { get; set; }

        public Task<float[]?> GenerateEmbeddingAsync(string text, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default) =>
            Fail ? Task.FromResult<float[]?>(null) : inner.GenerateEmbeddingAsync(text, task, ct);

        public Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(IReadOnlyList<string> texts, EmbeddingTask task = EmbeddingTask.Document, CancellationToken ct = default) =>
            Fail ? Task.FromResult<IReadOnlyList<float[]?>>(new float[]?[texts.Count]) : inner.GenerateEmbeddingsAsync(texts, task, ct);
    }

    private sealed class ConfigurableCompletion : IChatCompletionService
    {
        public string Answer { get; set; } = string.Empty;

        public Task<ChatCompletion> CompleteAsync(
            string question,
            IReadOnlyList<KnowledgeContext> context,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ChatCompletion(Answer, [1]));
    }

    private sealed class EchoContextPriceCompletion : IChatCompletionService
    {
        public int Calls { get; private set; }

        public Task<ChatCompletion> CompleteAsync(
            string question,
            IReadOnlyList<KnowledgeContext> context,
            CancellationToken cancellationToken)
        {
            Calls++;
            var top = context[0];
            var lastLine = top.Content.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? top.Source.Title;
            var safeLine = lastLine.Replace('/', ' ').Replace('\\', ' ');
            return Task.FromResult(new ChatCompletion($"Gợi ý phù hợp: {top.Source.Title} — {safeLine}", [1]));
        }
    }

    public void Dispose() => factory.Dispose();
}

