using System.ComponentModel.DataAnnotations;

namespace GameDistributionPlatform.Application.Ai;

public sealed record ChatSource(string Title, string Url, string SourceType);
public sealed record ChatHistoryTurn(
    string Question,
    string? Answer = null,
    IReadOnlyList<ChatSource>? Sources = null);
public sealed record ChatRequest(
    [Required, StringLength(500, MinimumLength = 2)] string Message,
    IReadOnlyList<ChatHistoryTurn>? History = null);
public sealed record ChatResponse(string Answer, IReadOnlyList<ChatSource> Sources);
public sealed record KnowledgeContext(
    ChatSource Source,
    string Content,
    Guid? GameId = null,
    string? Version = null,
    int? TotalMatchedGamesCount = null);
public sealed record KnowledgeIndexResult(int Embedded, int Reused, int Removed);
public sealed record ChatCompletion(string Answer, IReadOnlyList<int> SourceIds);

public enum ContextualFollowUpKind
{
    Price,
    IsFree,
    Categories,
    Availability,
    HowToBuy,
    SimilarGames,
    Requirements
}

public enum StandaloneDiscoveryKind
{
    FreeGames,
    DiscountedGames,
    DiscountedOrFreeGames,
    CheapestGames,
    MostExpensiveGames,
    CatalogCount,
    PublishedCatalogList,
    DirectGamePrice,
    DirectGameIsFree,
    DirectGameAvailability,
    DirectGameInfo,
    DirectGameRequirements,
    CompareTwoGames
}

public enum EmbeddingTask
{
    Document,
    Query
}

public interface IEmbeddingService
{
    Task<float[][]> EmbedAsync(IReadOnlyList<string> input, EmbeddingTask task, CancellationToken cancellationToken);
}

public interface ITextEmbeddingProvider
{
    Task<float[]?> GenerateEmbeddingAsync(
        string text,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<float[]?>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        EmbeddingTask task = EmbeddingTask.Document,
        CancellationToken cancellationToken = default);
}

public interface IAiKnowledgeCacheInvalidator
{
    long CurrentVersion { get; }
    void Invalidate();
}

public interface IChatCompletionService
{
    Task<ChatCompletion> CompleteAsync(string question, IReadOnlyList<KnowledgeContext> context, CancellationToken cancellationToken);
}

public interface IKnowledgeIngestionService
{
    Task<KnowledgeIndexResult> ReindexAsync(CancellationToken cancellationToken);
}

public interface IKnowledgeRetrievalService
{
    Task<IReadOnlyList<KnowledgeContext>> RetrieveAsync(string question, CancellationToken cancellationToken);
    Task<bool> AreCurrentAsync(IReadOnlyList<KnowledgeContext> context, CancellationToken cancellationToken);
}

public interface IAiGameDiscoveryService
{
    Task<ChatResponse?> AnswerContextualFollowUpAsync(
        ContextualFollowUpKind kind,
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        bool isEnglish,
        CancellationToken cancellationToken);

    Task<ChatResponse?> AnswerStandaloneDiscoveryAsync(
        StandaloneDiscoveryKind kind,
        string question,
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        bool isEnglish,
        CancellationToken cancellationToken);
}

public interface IRagChatService
{
    Task<ChatResponse> AskAsync(ChatRequest request, CancellationToken cancellationToken);
}

public interface IAiChatQuota
{
    void RequireChatPermit();
}

public sealed class AiException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
