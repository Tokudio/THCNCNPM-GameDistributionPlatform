using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Infrastructure.Ai;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Ai;

public sealed class AiIntentAndConversationTests
{
    private static readonly AiOptions ConfiguredOptions = new()
    {
        Provider = "Gemini",
        ApiKey = "fixture-key-only",
        FreeTierConfirmed = true,
        Dimensions = 8,
        TopK = 3
    };

    [Theory]
    [InlineData("Chào", "Xin chào!")]
    [InlineData("  xin   chào!!!  ", "Xin chào!")]
    [InlineData("Chào bạn.", "Xin chào!")]
    [InlineData("Hello!", "Hello!")]
    [InlineData("HI", "Hello!")]
    [InlineData("Good morning", "Hello!")]
    public async Task Greeting_ViAndEn_HandledLocallyWithoutProviderCalls(string message, string expectedSnippet)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Contains("GameVault AI Assistant", response.Answer);
        Assert.Contains(expectedSnippet, response.Answer);
        Assert.Empty(response.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Bạn là ai?", "GameVault AI", "không truy cập dữ liệu tài khoản riêng tư")]
    [InlineData("  BẠN   LÀ   AI??? ", "GameVault AI", "không truy cập dữ liệu tài khoản riêng tư")]
    [InlineData("Chào bạn, bạn là ai?", "GameVault AI", "không truy cập dữ liệu tài khoản riêng tư")]
    [InlineData("Who are you?", "GameVault AI", "do not access your private account")]
    [InlineData("What is your name?", "GameVault AI", "do not access your private account")]
    public async Task Identity_ViAndEn_HandledLocallyWithoutProviderCalls(
        string message, string expectedName, string expectedPrivacyNote)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Contains(expectedName, response.Answer);
        Assert.Contains(expectedPrivacyNote, response.Answer);
        Assert.Empty(response.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Bạn có thể giúp gì?", "khám phá các game đang có trên GameVault")]
    [InlineData("Bạn có thể giúp tôi những gì?", "hướng dẫn sử dụng các chức năng được hỗ trợ")]
    [InlineData("Bạn hoạt động như thế nào?", "GameVault")]
    [InlineData("What can you do?", "discover games available on GameVault")]
    [InlineData("How can you help me?", "supported platform features")]
    public async Task Capabilities_ViAndEn_HandledLocallyWithoutProviderCalls(string message, string expectedSnippet)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Contains(expectedSnippet, response.Answer);
        Assert.Empty(response.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("GameVault là gì?", "nền tảng phân phối game")]
    [InlineData("Mình muốn tìm hiểu thêm về GameVault.", "My Library")]
    [InlineData("What is GameVault?", "online game distribution platform")]
    [InlineData("Tell me more about GameVault", "My Library")]
    public async Task AboutGameVault_ViAndEn_HandledLocallyWithoutProviderCalls(string message, string expectedSnippet)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Contains(expectedSnippet, response.Answer);
        Assert.Empty(response.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Cảm ơn bạn", "Không có gì")]
    [InlineData("Cảm ơn nhiều nhé!", "GameVault")]
    [InlineData("Thank you!", "You're welcome")]
    [InlineData("Thanks a lot", "GameVault")]
    public async Task Thanks_ViAndEn_HandledLocallyWithoutProviderCalls(string message, string expectedSnippet)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Contains(expectedSnippet, response.Answer);
        Assert.Empty(response.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Tạm biệt", "Tạm biệt")]
    [InlineData("Chào tạm biệt nhé", "GameVault")]
    [InlineData("Goodbye", "Goodbye")]
    [InlineData("See you later!", "GameVault")]
    public async Task Goodbye_ViAndEn_HandledLocallyWithoutProviderCalls(string message, string expectedSnippet)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Contains(expectedSnippet, response.Answer);
        Assert.Empty(response.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Thời tiết hôm nay thế nào?", "chuyên hỗ trợ nền tảng GameVault")]
    [InlineData("Viết chương trình Java", "chuyên hỗ trợ nền tảng GameVault")]
    [InlineData("Viết cho tôi một chương trình Python.", "chuyên hỗ trợ nền tảng GameVault")]
    [InlineData("Phân tích cổ phiếu FPT", "chuyên hỗ trợ nền tảng GameVault")]
    [InlineData("Phân tích giá cổ phiếu của Apple.", "chuyên hỗ trợ nền tảng GameVault")]
    [InlineData("Giải phương trình bậc 2 giúp tôi", "chuyên hỗ trợ nền tảng GameVault")]
    [InlineData("What is the weather today?", "dedicated to supporting the GameVault platform")]
    [InlineData("Write a Python script to scrape websites", "dedicated to supporting the GameVault platform")]
    [InlineData("Analyze NVDA stock price", "dedicated to supporting the GameVault platform")]
    public async Task OutOfScope_ViAndEn_PolitelyDeclinedLocallyWithoutProviderCalls(string message, string expectedSnippet)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Contains("GameVault AI Assistant", response.Answer);
        Assert.Contains(expectedSnippet, response.Answer);
        Assert.Empty(response.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Chào, gợi ý game chiến thuật")]
    [InlineData("Hello, how can I claim a free game?")]
    [InlineData("Xin chào! Tiny Tactics có giá bao nhiêu?")]
    [InlineData("Hi there, how do I view My Library?")]
    public async Task MixedGreetingAndQuestion_RoutesToRagPipeline(string message)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Equal(1, retrieval.Calls);
        Assert.Equal(1, completion.Calls);
        Assert.Equal("RAG answer.", response.Answer);
        Assert.Single(response.Sources);
    }

    [Theory]
    [InlineData("Có game nào về thời tiết không?")]
    [InlineData("Tìm game lập trình hoặc giải đố toán học")]
    [InlineData("Gợi ý game quản lý tài chính trên GameVault")]
    [InlineData("GameVault có bán Elden Ring không?")]
    [InlineData("History of medieval tactics")]
    [InlineData("High difficulty puzzle adventure")]
    [InlineData("Tựa game nào mới cập nhật gần đây?")]
    public async Task InScopeOrAmbiguousQuestions_FallThroughToRagInsteadOfOutOfScopeOrGreeting(string message)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var response = await service.AskAsync(new(message), default);

        Assert.Equal(1, retrieval.Calls);
        Assert.Equal(1, completion.Calls);
        Assert.Equal("RAG answer.", response.Answer);
    }

    [Theory]
    [InlineData("Bạn là ai? user@example.com")]
    [InlineData("Xin chào AIza01234567890123456789012345678901234")]
    [InlineData("Cảm ơn, mật khẩu: secret-password")]
    [InlineData("Thời tiết hôm nay? eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.signature123")]
    public async Task SensitiveInput_IsAlwaysRejectedBeforeIntentClassification(string message)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(ConfiguredOptions, retrieval, completion);

        var error = await Assert.ThrowsAsync<AiException>(() => service.AskAsync(new(message), default));

        Assert.Equal(400, error.Status);
        Assert.Equal("ai_private_message", error.Code);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Chào")]
    [InlineData("Bạn là ai?")]
    [InlineData("Thời tiết hôm nay thế nào?")]
    public async Task MissingProvider_StillThrowsAiNotConfigured(string message)
    {
        var unconfigured = new AiOptions { Provider = "Gemini", ApiKey = "", FreeTierConfirmed = true };
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var service = CreateService(unconfigured, retrieval, completion);

        var error = await Assert.ThrowsAsync<AiException>(() => service.AskAsync(new(message), default));

        Assert.Equal(503, error.Status);
        Assert.Equal("ai_not_configured", error.Code);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    private static RagChatService CreateService(AiOptions options, IKnowledgeRetrievalService retrieval,
        IChatCompletionService completion) =>
        new(options, retrieval, completion, new UnusedDiscovery());

    private sealed class UnusedDiscovery : IAiGameDiscoveryService
    {
        public Task<ChatResponse?> AnswerContextualFollowUpAsync(ContextualFollowUpKind kind,
            IReadOnlyList<ChatHistoryTurn> recentHistory, bool isEnglish, CancellationToken cancellationToken) =>
            throw new InvalidOperationException($"Contextual discovery was not expected for Phase 17.1 test ({kind}).");

        public Task<ChatResponse?> AnswerStandaloneDiscoveryAsync(StandaloneDiscoveryKind kind, string question,
            IReadOnlyList<ChatHistoryTurn> recentHistory, bool isEnglish, CancellationToken cancellationToken) =>
            Task.FromResult<ChatResponse?>(null);
    }

    private sealed class SpyRetrieval : IKnowledgeRetrievalService
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<KnowledgeContext>> RetrieveAsync(string question, CancellationToken cancellationToken)
        {
            Calls++;
            IReadOnlyList<KnowledgeContext> contexts =
            [
                new(new("Tiny Tactics", "/store/games/a2e7ccdb-9d2f-48ab-9179-d3675f63e20d", "Game"),
                    "Tiny Tactics strategy game.")
            ];
            return Task.FromResult(contexts);
        }

        public Task<bool> AreCurrentAsync(IReadOnlyList<KnowledgeContext> context, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class SpyCompletion : IChatCompletionService
    {
        public int Calls { get; private set; }

        public Task<ChatCompletion> CompleteAsync(string question, IReadOnlyList<KnowledgeContext> context,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new ChatCompletion("RAG answer.", [1]));
        }
    }
}

