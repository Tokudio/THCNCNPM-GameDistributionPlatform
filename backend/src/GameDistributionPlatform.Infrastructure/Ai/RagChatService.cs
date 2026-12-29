using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.Ai;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed partial class RagChatService(
    AiOptions options,
    IKnowledgeRetrievalService retrieval,
    IChatCompletionService chat,
    IAiGameDiscoveryService discovery,
    ILogger<RagChatService>? logger = null,
    IAiChatQuota? quota = null,
    IMemoryCache? cache = null,
    IAiKnowledgeCacheInvalidator? cacheInvalidator = null)
    : IRagChatService
{
    private static readonly ChatResponse NoContext = new(
        "Xin lỗi, mình chưa tìm thấy thông tin phù hợp trong dữ liệu GameVault.", []);

    public async Task<ChatResponse> AskAsync(ChatRequest request, CancellationToken cancellationToken)
    {
        using var totalTiming = new AiStageTiming(logger, "rag_total");
        cancellationToken.ThrowIfCancellationRequested();
        var question = request.Message.Trim();
        if (question.Length is < 2 or > 500)
            throw new AiException(400, "ai_invalid_message", "Câu hỏi cần từ 2 đến 500 ký tự.");
        if (AiText.ContainsSensitiveInput(question))
            throw new AiException(400, "ai_private_message", "Vui lòng bỏ email, token hoặc khóa API khỏi câu hỏi.");
        var recentHistory = AiContextResolver.ValidateAndSliceHistory(request.History);
        options.RequireProvider();

        AiIntentMatch intent;
        using (new AiStageTiming(logger, "intent_detection"))
            intent = AiIntentClassifier.Classify(question);

        if (AiConversationHandler.TryHandle(intent, out var localResponse))
        {
            logger?.LogInformation("AI intent {Intent} ({Language}) handled locally; no provider call.",
                intent.Intent, intent.Language);
            return localResponse;
        }

        if (intent.Intent == AiIntent.ContextualFollowUp && intent.FollowUpKind is { } followUpKind)
        {
            var contextualResponse = await discovery.AnswerContextualFollowUpAsync(
                followUpKind, recentHistory, intent.Language == AiLanguage.English, cancellationToken);
            if (contextualResponse is not null)
            {
                logger?.LogInformation("AI contextual follow-up {Kind} ({Language}) handled via SQL; no provider call.",
                    followUpKind, intent.Language);
                return contextualResponse;
            }
        }

        if (intent.Intent == AiIntent.StandaloneDiscovery && intent.StandaloneKind is { } standaloneKind)
        {
            var discoveryResponse = await discovery.AnswerStandaloneDiscoveryAsync(
                standaloneKind, question, recentHistory, intent.Language == AiLanguage.English, cancellationToken);
            if (discoveryResponse is not null)
            {
                logger?.LogInformation("AI standalone discovery {Kind} ({Language}) handled via SQL; no provider call.",
                    standaloneKind, intent.Language);
                return discoveryResponse;
            }
        }

        // Layer 2 — RAG Response Cache: only for standalone open-ended queries (no history, never Privacy*, never errors)
        var canUseResponseCache = options.EnableResponseCache &&
            cache is not null &&
            cacheInvalidator is not null &&
            recentHistory.Count == 0;

        string? responseCacheKey = null;
        if (canUseResponseCache)
        {
            var normalizedKey = AiIntentClassifier.Normalize(question);
            responseCacheKey = $"ai:rag:resp:v{cacheInvalidator!.CurrentVersion}:{normalizedKey}";
            if (cache!.TryGetValue(responseCacheKey, out ChatResponse? cachedResponse) && cachedResponse is not null)
            {
                logger?.LogInformation("AI RAG response cache hit (version {Version}); no provider call.",
                    cacheInvalidator.CurrentVersion);
                return cachedResponse;
            }
        }

        // Only consume hourly Gemini chat quota when falling through to the provider-backed RAG pipeline.
        quota?.RequireChatPermit();

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(38));
        try
        {
            var (ragResponse, canCacheResult) = await AnswerAsync(question, deadline.Token);
            if (canUseResponseCache && responseCacheKey is not null && canCacheResult)
            {
                cache!.Set(responseCacheKey, ragResponse, new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(options.ResponseCacheMinutes)
                });
            }
            return ragResponse;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger?.LogInformation("AI total request deadline exceeded.");
            throw new AiException(504, "ai_request_timeout", "Trợ lý AI phản hồi quá lâu.");
        }
    }

    private async Task<(ChatResponse Response, bool CanCache)> AnswerAsync(string question, CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeContext> context;
        var vectorSearchUsed = true;
        using (new AiStageTiming(logger, "retrieval_total"))
        {
            if (retrieval is HybridKnowledgeRetrievalService hybrid)
            {
                var breakdown = await hybrid.EvaluateRetrievalAsync(question, cancellationToken);
                context = breakdown.Contexts;
                vectorSearchUsed = breakdown.VectorSearchUsed;
            }
            else
            {
                context = await retrieval.RetrieveAsync(question, cancellationToken);
            }
        }
        if (context.Count == 0) return (NoContext, false);

        ChatCompletion response;
        using (new AiStageTiming(logger, "chat_generation"))
            response = await chat.CompleteAsync(question, context, cancellationToken);
        using var citationTiming = new AiStageTiming(logger, "citation_validation");
        var answer = response.Answer.Trim();
        if (answer.Length is 0 or > 1800 || UnsafeOutput().IsMatch(answer) || response.SourceIds.Count == 0 ||
            response.SourceIds.Any(id => id <= 0 || id > context.Count) ||
            !await retrieval.AreCurrentAsync(context, cancellationToken))
            return (NoContext, false);
        var sources = response.SourceIds.Select(id => context[id - 1].Source).Distinct().ToArray();
        var canCache = sources.Length > 0 && (!options.EnableVectorSearch || vectorSearchUsed);
        return (new(answer, sources), canCache);
    }

    internal static bool IsUnsafeOutput(string text) => UnsafeOutput().IsMatch(text);

    // Block external URLs/domains, javascript:, HTML tags, Windows/UNC backslashes, and internal/admin/API routes,
    // while allowing natural Vietnamese/gaming slash phrases such as "VNPay/Ví", "Sáng/Tối", "Action/RPG", "PC/Laptop".
    [GeneratedRegex(@"https?\s*:|javascript\s*:|www\.|[\w-]+\.(com|net|org|vn|io)\b|\\|(?<![\p{L}\p{N}])/(?:admin|api|swagger|openapi|hubs|uploads|app_data|etc|var|usr|home|root|bin|windows)\b|[<>]", RegexOptions.IgnoreCase)]
    private static partial Regex UnsafeOutput();
}

internal static partial class AiText
{
    internal static bool ContainsSensitiveInput(string text) => SensitiveInput().IsMatch(text);
    internal static string Redact(string text) => SensitiveInput().Replace(text, "[ẩn]");

    [GeneratedRegex(@"[^\s@]+@[^\s@]+|\beyJ[\w-]+\.[\w-]+\.[\w-]+\b|\bsk-[\w-]+|(?<![\w-])AIza[\w-]{35}(?![\w-])|\b(?:password|mật khẩu)\s*[:=]\s*\S+", RegexOptions.IgnoreCase)]
    private static partial Regex SensitiveInput();
}
