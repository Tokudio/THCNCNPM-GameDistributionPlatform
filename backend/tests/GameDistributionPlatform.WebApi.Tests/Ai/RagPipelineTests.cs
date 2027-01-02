using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Ai;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Ai;

public sealed class RagPipelineTests : IDisposable
{
    private readonly CustomWebApplicationFactory factory = new();
    private static readonly AiOptions Options = new() { ApiKey = "fixture", Dimensions = 8, TopK = 3 };

    [Theory]
    [InlineData("chào")]
    [InlineData("Xin chào!")]
    [InlineData("Chào bạn")]
    [InlineData("HELLO")]
    public async Task SimpleGreetingDoesNotReadIndexOrCallProvider(string message)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var provider = new TestEmbeddings();
        var completion = new TestCompletion();
        var rag = new RagChatService(Options, new KnowledgeRetrievalService(db, provider, Options), completion,
            new AiGameDiscoveryService(db, new AiContextResolver(db)));
        var response = await rag.AskAsync(new(message), default);
        Assert.Contains("GameVault AI Assistant", response.Answer);
        Assert.Empty(response.Sources);
        Assert.Empty(provider.Inputs);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task GreetingWithQuestionStillRequiresIndexAndSensitiveInputIsRejected()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var provider = new TestEmbeddings();
        var completion = new TestCompletion();
        var rag = new RagChatService(Options, new KnowledgeRetrievalService(db, provider, Options), completion,
            new AiGameDiscoveryService(db, new AiContextResolver(db)));
        var question = await Assert.ThrowsAsync<AiException>(() => rag.AskAsync(new("Chào, gợi ý game"), default));
        Assert.Equal("ai_index_empty", question.Code);
        var sensitive = await Assert.ThrowsAsync<AiException>(() => rag.AskAsync(new("Chào private@example.test"), default));
        Assert.Equal("ai_private_message", sensitive.Code);
        Assert.Empty(provider.Inputs);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task BoundedIngestionOnlyIndexesPublishedDataAndReusesMatchingChunks()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var published = AddGame(db, "Strategy fixture", GameStatus.Published, string.Join(' ', Enumerable.Repeat("strategy", 260)));
        AddGame(db, "Hidden fixture", GameStatus.Draft, "draft sentinel");
        db.Users.Add(new ApplicationUser { UserName = "private@example.test", Email = "private@example.test" });
        db.GameReviews.Add(new GameReview(published.Id, db.Users.Local.Single().Id, 5, "review sentinel", DateTime.UtcNow));
        await db.SaveChangesAsync();
        var provider = new TestEmbeddings();
        var service = new KnowledgeIngestionService(db, provider, Options, TimeProvider.System, new());
        var first = await service.ReindexAsync(default);
        var chunks = await db.AiKnowledgeChunks.OrderBy(row => row.Ordinal).ToListAsync();

        Assert.Equal(chunks.Count, first.Embedded);
        Assert.True(chunks.Count(row => row.SourceId == published.Id) >= 2);
        Assert.All(chunks, row =>
        {
            Assert.InRange(row.Content.Length, 1, 1100);
            Assert.Equal(32, row.EmbeddingData.Length);
        });
        Assert.DoesNotContain(provider.Inputs, text => text.Contains("sentinel") || text.Contains("private@example.test"));
        Assert.Contains(chunks, row => row.SourceType == "Guide" && row.SourceUrl == "/library");

        var calls = provider.Inputs.Count;
        var second = await service.ReindexAsync(default);
        Assert.Equal(new KnowledgeIndexResult(0, first.Embedded, 0), second);
        Assert.Equal(calls, provider.Inputs.Count);
        Assert.All(provider.Tasks, task => Assert.Equal(EmbeddingTask.Document, task));
    }

    [Fact]
    public async Task RetrievalUsesCosineTopKAndChecksCurrentPublicationAndPricing()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var game = AddGame(db, "Strategy fixture", GameStatus.Published, "A strategy game.");
        await db.SaveChangesAsync();
        var provider = new TestEmbeddings();
        var indexing = new KnowledgeIngestionService(db, provider, Options, TimeProvider.System, new());
        var retrieval = new KnowledgeRetrievalService(db, provider, Options);
        await indexing.ReindexAsync(default);
        game.Price = 19000;
        game.DiscountPercent = 20;
        await db.SaveChangesAsync();

        var selected = await retrieval.RetrieveAsync("strategy recommendation", default);
        var hit = Assert.Single(selected);
        Assert.Equal(EmbeddingTask.Query, provider.Tasks.Last());
        Assert.Equal(game.Id, hit.GameId);
        Assert.Contains("19.000 ₫", hit.Content);
        Assert.Contains("20%", hit.Content);
        Assert.Contains("15.200 ₫", hit.Content);
        Assert.EndsWith(game.Id.ToString("D"), hit.Source.Url);
        Assert.True(await retrieval.AreCurrentAsync(selected, default));
        game.Status = GameStatus.Archived;
        await db.SaveChangesAsync();
        Assert.False(await retrieval.AreCurrentAsync(selected, default));
        Assert.Empty(await retrieval.RetrieveAsync("strategy recommendation", default));
        Assert.Equal(1, (await indexing.ReindexAsync(default)).Removed);
    }

    [Fact]
    public async Task RagUsesOnlySelectedSourceIdsAndStopsWithoutRelevantOrCurrentData()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var game = AddGame(db, "Strategy fixture", GameStatus.Published, "A strategy game.");
        await db.SaveChangesAsync();
        var provider = new TestEmbeddings();
        await new KnowledgeIngestionService(db, provider, Options, TimeProvider.System, new()).ReindexAsync(default);
        var completion = new TestCompletion();
        var rag = new RagChatService(Options, new KnowledgeRetrievalService(db, provider, Options), completion,
            new AiGameDiscoveryService(db, new AiContextResolver(db)));

        var missing = await rag.AskAsync(new("astronomy"), default);
        Assert.Empty(missing.Sources);
        Assert.Equal(0, completion.Calls);

        var found = await rag.AskAsync(new("strategy recommendation"), default);
        Assert.Equal("Trò chơi chiến thuật.", found.Answer);
        Assert.Equal($"/store/games/{game.Id:D}", Assert.Single(found.Sources).Url);
        Assert.False(db.ChangeTracker.HasChanges());
        completion.Result = new("Unknown citation", [99]);
        Assert.Empty((await rag.AskAsync(new("strategy recommendation"), default)).Sources);
        completion.Result = new("https://fake.example/game", [1]);
        Assert.Empty((await rag.AskAsync(new("strategy recommendation"), default)).Sources);
        var privacy = await Assert.ThrowsAsync<AiException>(() => rag.AskAsync(new("Hỏi về private@example.test"), default));
        Assert.Equal("ai_private_message", privacy.Code);
        foreach (var privateQuestion in new[] { "Hỏi về AIza" + new string('x', 34) + "-", "mật khẩu: fixture-password" })
        {
            var calls = provider.Tasks.Count;
            var rejected = await Assert.ThrowsAsync<AiException>(() => rag.AskAsync(new(privateQuestion), default));
            Assert.Equal("ai_private_message", rejected.Code);
            Assert.Equal(calls, provider.Tasks.Count);
        }

        completion.Result = new("Trò chơi chiến thuật.", [1]);
        completion.BeforeAnswer = async () => { game.Price = 100; await db.SaveChangesAsync(); };
        Assert.Empty((await rag.AskAsync(new("strategy recommendation"), default)).Sources);
    }

    [Fact]
    public async Task RetrievalCapsResultsAndRanksBeforeSelecting()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        for (var index = 0; index < 5; index++)
            AddGame(db, $"Strategy {index}", GameStatus.Published, index == 4 ? "primary match" : "secondary match");
        await db.SaveChangesAsync();
        var provider = new TestEmbeddings();
        await new KnowledgeIngestionService(db, provider, Options, TimeProvider.System, new()).ReindexAsync(default);
        var ranked = await new KnowledgeRetrievalService(db, provider, Options).RetrieveAsync("strategy recommendation", default);
        Assert.Equal(3, ranked.Count);
        Assert.Equal("Strategy 4", ranked[0].Source.Title);
    }

    [Fact]
    public async Task SwitchingProviderRequiresReindexAndDoesNotMixModelsOrInvalidVectors()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        AddGame(db, "Strategy fixture", GameStatus.Published, "A strategy game.");
        await db.SaveChangesAsync();
        var provider = new TestEmbeddings();
        await new KnowledgeIngestionService(db, provider, Options, TimeProvider.System, new()).ReindexAsync(default);
        var gemini = new AiOptions
        {
            Provider = "Gemini", ApiKey = "fixture", FreeTierConfirmed = true, Dimensions = 8,
            EmbeddingModel = "gemini-embedding-001", ChatModel = "gemini-3.5-flash-lite"
        };
        var retrieval = new KnowledgeRetrievalService(db, provider, gemini);
        var calls = provider.Inputs.Count;
        var error = await Assert.ThrowsAsync<AiException>(() => retrieval.RetrieveAsync("strategy recommendation", default));
        Assert.Equal("ai_index_empty", error.Code);
        Assert.Equal(calls, provider.Inputs.Count);
        var index = new KnowledgeIngestionService(db, provider, gemini, TimeProvider.System, new());
        var migrated = await index.ReindexAsync(default);
        Assert.True(migrated.Embedded > 0);
        var rows = await db.AiKnowledgeChunks.ToListAsync();
        Assert.All(rows, row => Assert.Equal(gemini.EmbeddingStorageIdentity, row.EmbeddingModel));
        Assert.Equal(0, (await index.ReindexAsync(default)).Embedded);
        Assert.Single(await retrieval.RetrieveAsync("strategy recommendation", default));

        foreach (var row in rows) row.EmbeddingModel = "OpenAI:gemini-embedding-001";
        await db.SaveChangesAsync();
        Assert.Equal("ai_index_empty", (await Assert.ThrowsAsync<AiException>(() =>
            retrieval.RetrieveAsync("strategy recommendation", default))).Code);
        foreach (var row in rows) row.EmbeddingModel = "Gemini:other-model";
        await db.SaveChangesAsync();
        Assert.Equal("ai_index_empty", (await Assert.ThrowsAsync<AiException>(() =>
            retrieval.RetrieveAsync("strategy recommendation", default))).Code);
        foreach (var row in rows)
        {
            row.EmbeddingModel = gemini.EmbeddingStorageIdentity;
            row.EmbeddingData = new byte[32];
        }
        await db.SaveChangesAsync();
        Assert.Equal("ai_index_empty", (await Assert.ThrowsAsync<AiException>(() =>
            retrieval.RetrieveAsync("strategy recommendation", default))).Code);
        Assert.Equal(rows.Count, (await index.ReindexAsync(default)).Embedded);
    }

    [Fact]
    public async Task MidReindexFailureCheckpointsCompletedBatchesAndNextRunReusesAndPurgesOrphanGuide()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        for (var i = 0; i < 13; i++)
            AddGame(db, $"Game {i}", GameStatus.Published, "A strategy game.");
        await db.SaveChangesAsync();
        var provider = new TestEmbeddings();
        await new KnowledgeIngestionService(db, provider, Options, TimeProvider.System, new()).ReindexAsync(default);
        var orphanGuide = new AiKnowledgeChunk
        {
            SourceType = "Guide", SourceId = Guid.NewGuid(), Title = "Obsolete guide", Content = "Removed guide content",
            SourceUrl = "/obsolete", ContentHash = "obsolete-hash", EmbeddingModel = "Other:model",
            EmbeddingDimensions = 8, EmbeddingData = new byte[32], CreatedAtUtc = DateTime.UtcNow
        };
        db.AiKnowledgeChunks.Add(orphanGuide);
        await db.SaveChangesAsync();

        var gemini = new AiOptions
        {
            Provider = "Gemini", ApiKey = "fixture", FreeTierConfirmed = true, Dimensions = 8,
            EmbeddingModel = "gemini-embedding-001", ChatModel = "gemini-3.5-flash-lite",
            EmbedBatchSize = 12, ReindexMaxRetries = 0
        };
        var failingProvider = new TestEmbeddings { FailAfterBatches = 1 };
        var index = new KnowledgeIngestionService(db, failingProvider, gemini, TimeProvider.System, new());
        Assert.Equal("ai_provider_rate_limit", (await Assert.ThrowsAsync<AiException>(() => index.ReindexAsync(default))).Code);
        Assert.False(db.ChangeTracker.HasChanges());

        // Batch 1 (12 chunks) must be checkpointed in SQL Server even when batch 2 fails with 429
        var checkpointedCount = await db.AiKnowledgeChunks.AsNoTracking()
            .CountAsync(row => row.EmbeddingModel == gemini.EmbeddingStorageIdentity);
        Assert.Equal(12, checkpointedCount);

        // Orphan guide is not deleted until a full run completes cleanly
        Assert.NotNull(await db.AiKnowledgeChunks.AsNoTracking().SingleOrDefaultAsync(row => row.Id == orphanGuide.Id));

        // Resume run automatically reuses the 12 checkpointed chunks, finishes remaining chunks, and purges the orphan guide
        var resumeProvider = new TestEmbeddings();
        var resumed = await new KnowledgeIngestionService(db, resumeProvider, gemini, TimeProvider.System, new()).ReindexAsync(default);
        Assert.Equal(12, resumed.Reused);
        Assert.True(resumed.Embedded > 0);
        Assert.Equal(1, resumed.Removed);
        Assert.Null(await db.AiKnowledgeChunks.AsNoTracking().SingleOrDefaultAsync(row => row.Id == orphanGuide.Id));
    }

    private static Game AddGame(AppDbContext db, string title, GameStatus status, string description)
    {
        var game = new Game { Title = title, Slug = Guid.NewGuid().ToString("N"), Description = description, Status = status, Price = 10000 };
        db.Games.Add(game);
        return game;
    }

    private sealed class TestEmbeddings : IEmbeddingService
    {
        public List<string> Inputs { get; } = [];
        public List<EmbeddingTask> Tasks { get; } = [];
        public int? FailAfterBatches { get; init; }
        public Task<float[][]> EmbedAsync(IReadOnlyList<string> input, EmbeddingTask task, CancellationToken ct)
        {
            if (Tasks.Count == FailAfterBatches)
                throw new AiException(429, "ai_provider_rate_limit", "Fixture quota");
            Tasks.Add(task);
            Inputs.AddRange(input);
            return Task.FromResult(input.Select(text =>
            {
                if (text.Contains("secondary match")) return new float[] { 1, 1, 0, 0, 0, 0, 0, 0 };
                if (text.Contains("strategy", StringComparison.OrdinalIgnoreCase)) return new float[] { 1, 0, 0, 0, 0, 0, 0, 0 };
                if (text == "astronomy") return new float[] { 0, 0, 1, 0, 0, 0, 0, 0 };
                return new float[] { 0, 1, 0, 0, 0, 0, 0, 0 };
            }).ToArray());
        }
    }

    private sealed class TestCompletion : IChatCompletionService
    {
        public int Calls { get; private set; }
        public ChatCompletion Result { get; set; } = new("Trò chơi chiến thuật.", [1]);
        public Func<Task>? BeforeAnswer { get; set; }
        public async Task<ChatCompletion> CompleteAsync(string question, IReadOnlyList<KnowledgeContext> context, CancellationToken ct)
        {
            Calls++;
            Assert.Single(context);
            if (BeforeAnswer is not null) await BeforeAnswer();
            return Result;
        }
    }

    public void Dispose() => factory.Dispose();
}
