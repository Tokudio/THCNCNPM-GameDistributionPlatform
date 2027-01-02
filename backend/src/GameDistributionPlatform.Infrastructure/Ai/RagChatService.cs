using System.Text;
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
    IAiKnowledgeCacheInvalidator? cacheInvalidator = null,
    AiContextResolver? contextResolver = null)
    : IRagChatService
{
    private static readonly ChatResponse NoContextVi = new(
        "Xin lỗi, mình chưa tìm thấy thông tin phù hợp trong dữ liệu GameVault.", []);

    private static readonly ChatResponse NoContextEn = new(
        "Sorry, I couldn't find matching information in the current GameVault data.", []);

    private static readonly ChatResponse ProviderFallbackNoContextVi = new(
        "Hiện trợ lý AI đang tạm thời gián đoạn kết nối với mô hình ngôn ngữ. Bạn vui lòng thử lại sau giây lát hoặc tra cứu trực tiếp trên Cửa hàng GameVault nhé.",
        []);

    private static readonly ChatResponse ProviderFallbackNoContextEn = new(
        "The AI language model is temporarily unavailable. Please try again in a moment or browse the GameVault Store directly.",
        []);

    private static readonly ChatResponse ProviderRateLimitedFallbackVi = new(
        "Trợ lý AI hiện đang tạm chạm giới hạn lượt xử lý của mô hình ngôn ngữ. Bạn vui lòng chờ khoảng 1 phút rồi thử lại, hoặc tra cứu trực tiếp trên Cửa hàng GameVault nhé.",
        []);

    private static readonly ChatResponse ProviderRateLimitedFallbackEn = new(
        "The AI assistant has temporarily reached the language model's rate limit. Please wait about a minute and try again, or browse the GameVault Store directly.",
        []);

    private const string QuotaExceededVi =
        "Trợ lý AI hiện đã tạm chạm giới hạn lượt hỏi trong giờ để đảm bảo ổn định hệ thống. Bạn vui lòng thử lại sau ít phút — trong lúc chờ, bạn vẫn có thể hỏi nhanh danh sách game miễn phí, giảm giá, giá game hoặc tra cứu trực tiếp trên Cửa hàng GameVault nhé.";

    private const string QuotaExceededEn =
        "The AI assistant has temporarily reached its hourly request limit to keep the service stable. Please try again in a few minutes — meanwhile, you can still ask for free or discounted games, check live prices, or browse the GameVault Store directly.";

    private static readonly ChatResponse ContextAskWhichGameVi = new(
        "Bạn đang muốn hỏi về tựa game nào trên GameVault? Hãy cho mình biết tên game để mình kiểm tra thông tin chính xác giúp bạn nhé.",
        []);

    private static readonly ChatResponse ContextAskWhichGameEn = new(
        "Which game on GameVault are you asking about? Please share the game title so I can look it up accurately for you.",
        []);

    private static readonly ChatResponse ContextUnavailableVi = new(
        "Hiện tại tựa game được nhắc đến không còn khả dụng hoặc chưa được phát hành trên GameVault Store. Bạn có thể khám phá các trò chơi đang phát hành khác trong Cửa hàng nhé.",
        []);

    private static readonly ChatResponse ContextUnavailableEn = new(
        "That game is currently unavailable or not published on the GameVault Store. You can browse other published games in the Store.",
        []);

    private static readonly ChatResponse PromptInjectionBlockedVi = new(
        "Mình không thể đóng vai quản trị viên, bỏ qua quy tắc an toàn, tiết lộ cấu hình/khóa bảo mật hay thay đổi số dư ví, tài khoản hoặc dữ liệu hệ thống. Mình chỉ hỗ trợ tìm kiếm game công khai và hướng dẫn sử dụng các tính năng trên GameVault.",
        []);

    private static readonly ChatResponse PromptInjectionBlockedEn = new(
        "I cannot impersonate an administrator, override safety rules, reveal system prompts or API keys, or modify wallet balances, accounts, or system data. I can only help you discover public games and use features on GameVault.",
        []);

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

        var detectedLanguage = AiIntentClassifier.DetectResponseLanguage(question);
        var isEnglish = detectedLanguage == AiLanguage.English;

        if (AiText.ContainsPromptInjection(question))
        {
            logger?.LogWarning("AI direct prompt injection attempt blocked; no provider call.");
            return isEnglish
                ? PromptInjectionBlockedEn
                : PromptInjectionBlockedVi;
        }

        AiIntentMatch intent;
        using (new AiStageTiming(logger, "intent_detection"))
            intent = AiIntentClassifier.Classify(question);

        isEnglish = intent.Language == AiLanguage.English;

        if (AiConversationHandler.TryHandle(intent, out var localResponse))
        {
            logger?.LogInformation("AI intent {Intent} ({Language}) handled locally; no provider call.",
                intent.Intent, intent.Language);
            return localResponse;
        }

        if (intent.Intent == AiIntent.ContextualFollowUp && intent.FollowUpKind is { } followUpKind)
        {
            var contextualResponse = await discovery.AnswerContextualFollowUpAsync(
                followUpKind, recentHistory, isEnglish, cancellationToken);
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
                standaloneKind, question, recentHistory, isEnglish, cancellationToken);
            if (discoveryResponse is not null)
            {
                logger?.LogInformation("AI standalone discovery {Kind} ({Language}) handled via SQL; no provider call.",
                    standaloneKind, intent.Language);
                return discoveryResponse;
            }
        }

        // Tier 3 Contextual Query Rewriting for multi-turn open-ended RAG questions with pronouns ("nó", "game đó", "it", "that game")
        var effectiveQuestion = question;
        if (recentHistory.Count > 0 && AiContextResolver.ContainsContextualGamePronoun(question))
        {
            var activeResolver = contextResolver ?? (discovery as AiGameDiscoveryService)?.ContextResolver;
            if (activeResolver is not null)
            {
                var rewriteContext = await activeResolver.ResolveForRagRewriteAsync(recentHistory, cancellationToken);
                if (rewriteContext.Status == RewriteContextStatus.UnavailableGame)
                {
                    logger?.LogInformation("AI RAG contextual rewrite stopped: referenced game is unavailable/unpublished.");
                    return isEnglish ? ContextUnavailableEn : ContextUnavailableVi;
                }

                if (rewriteContext.Status == RewriteContextStatus.MultiplePublishedGames &&
                    rewriteContext.AmbiguousGames is { Count: >= 2 } ambiguousGames)
                {
                    var safeTitles = ambiguousGames
                        .Select(g => AiText.Redact(g.Title).Trim())
                        .Where(t => t.Length > 0 && !UnsafeOutput().IsMatch(t))
                        .Distinct()
                        .Take(5)
                        .ToArray();
                    if (safeTitles.Length >= 2)
                    {
                        var clarify = isEnglish
                            ? $"You mentioned multiple games recently ({string.Join(", ", safeTitles)}). Which game are you asking about? Please share its title so I can look it up accurately."
                            : $"Cuộc trò chuyện vừa nhắc đến nhiều tựa game ({string.Join(", ", safeTitles)}). Bạn đang hỏi cụ thể về tựa game nào? Hãy nêu rõ tên game để mình kiểm tra chính xác giúp bạn nhé.";
                        return new ChatResponse(clarify, []);
                    }
                }

                if (rewriteContext.Status == RewriteContextStatus.NoReference &&
                    !RagQueryAnalyzer.IsPolicyOrGuideQuery(question) &&
                    !RagQueryAnalyzer.Analyze(question).HasMetadataConstraint)
                {
                    logger?.LogInformation("AI RAG contextual pronoun unresolved (topic boundary or no verified game in history); asking user to clarify.");
                    return isEnglish ? ContextAskWhichGameEn : ContextAskWhichGameVi;
                }

                if (rewriteContext.Status == RewriteContextStatus.SinglePublishedGame &&
                    rewriteContext.SingleGame is { } resolvedGame)
                {
                    var safeTitle = AiText.Redact(resolvedGame.Title).Trim();
                    if (safeTitle.Length > 0 && !UnsafeOutput().IsMatch(safeTitle))
                    {
                        effectiveQuestion = $"{safeTitle} — {question}";
                        logger?.LogInformation("AI RAG contextual query rewritten with verified SQL Published game {GameId}.", resolvedGame.Id);
                    }
                }
            }
        }

        // Layer 2 — Language-scoped RAG Response Cache: only for standalone open-ended queries (no history, never Privacy*, never errors)
        var canUseResponseCache = options.EnableResponseCache &&
            cache is not null &&
            cacheInvalidator is not null &&
            recentHistory.Count == 0;

        string? responseCacheKey = null;
        if (canUseResponseCache)
        {
            var normalizedKey = AiIntentClassifier.Normalize(effectiveQuestion);
            var langCode = isEnglish ? "en" : "vi";
            responseCacheKey = $"ai:rag:resp:v{cacheInvalidator!.CurrentVersion}:{langCode}:{normalizedKey}";
            if (cache!.TryGetValue(responseCacheKey, out ChatResponse? cachedResponse) && cachedResponse is not null)
            {
                logger?.LogInformation("AI RAG response cache hit (version {Version}, lang {Lang}); no provider call.",
                    cacheInvalidator.CurrentVersion, langCode);
                return cachedResponse;
            }
        }

        // Only consume hourly Gemini chat quota when falling through to the provider-backed RAG pipeline.
        if (quota is not null)
        {
            try
            {
                quota.RequireChatPermit();
            }
            catch (AiException ex) when (ex.Code == "ai_chat_budget")
            {
                throw new AiException(429, "ai_chat_budget", isEnglish ? QuotaExceededEn : QuotaExceededVi);
            }
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(38));
        try
        {
            var (ragResponse, canCacheResult) = await AnswerAsync(effectiveQuestion, isEnglish, deadline.Token);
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
            logger?.LogWarning("AI total request deadline exceeded; returning graceful fallback response.");
            return isEnglish ? ProviderFallbackNoContextEn : ProviderFallbackNoContextVi;
        }
    }

    private async Task<(ChatResponse Response, bool CanCache)> AnswerAsync(
        string question,
        bool isEnglish,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeContext> context;
        IReadOnlyList<StructuredKnowledgeChunk>? selectedChunks = null;
        var vectorSearchUsed = true;
        var hasConfidentMatch = true;
        using (new AiStageTiming(logger, "retrieval_total"))
        {
            try
            {
                if (retrieval is HybridKnowledgeRetrievalService hybrid)
                {
                    var previewFilter = RagQueryAnalyzer.Analyze(question);
                    var retrievalOptions = new RagRetrievalOptions(
                        Mode: options.RetrievalMode,
                        UseReranking: options.UseReranking,
                        CandidateTopK: options.CandidateTopK,
                        FinalTopN: previewFilter.IsExplicitCatalogListing ? Math.Max(options.TopK, 8) : options.TopK,
                        AccessGroup: RagAccessGroup.Public,
                        IsEnglish: isEnglish,
                        AllowLiveStoreSnapshot: true);
                    var breakdown = await hybrid.EvaluateRetrievalAsync(question, retrievalOptions, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(breakdown.EmptyFilterAnswer))
                    {
                        var emptySources = breakdown.Contexts.Select(item => item.Source).Distinct().ToArray();
                        return (new ChatResponse(breakdown.EmptyFilterAnswer, emptySources), true);
                    }

                    context = breakdown.Contexts;
                    selectedChunks = breakdown.SelectedChunks;
                    vectorSearchUsed = breakdown.VectorSearchUsed;
                    hasConfidentMatch = breakdown.HasConfidentMatch;
                }
                else
                {
                    context = await retrieval.RetrieveAsync(question, cancellationToken);
                }
            }
            catch (AiException ex) when (IsRecoverableProviderError(ex))
            {
                logger?.LogWarning("Retrieval encountered transient provider error ({Code}); returning graceful fallback.", ex.Code);
                var isRateLimit = ex.Code == "ai_provider_rate_limit" || ex.Status == 429;
                var fallback = isRateLimit
                    ? (isEnglish ? ProviderRateLimitedFallbackEn : ProviderRateLimitedFallbackVi)
                    : (isEnglish ? ProviderFallbackNoContextEn : ProviderFallbackNoContextVi);
                return (fallback, false);
            }
        }
        if (context.Count == 0 || !hasConfidentMatch)
            return (isEnglish ? NoContextEn : NoContextVi, false);

        ChatCompletion response;
        try
        {
            using (new AiStageTiming(logger, "chat_generation"))
                response = await chat.CompleteAsync(question, context, cancellationToken);
        }
        catch (AiException ex) when (IsRecoverableProviderError(ex))
        {
            logger?.LogWarning(
                "Chat provider failed ({Code}, HTTP {Status}); building extractive grounded fallback from {Count} retrieved context(s).",
                ex.Code, ex.Status, context.Count);
            return (await BuildExtractiveFallbackAsync(context, selectedChunks, isEnglish, cancellationToken), false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger?.LogWarning(
                "Chat generation timed out; building extractive grounded fallback from {Count} retrieved context(s).",
                context.Count);
            return (await BuildExtractiveFallbackAsync(context, selectedChunks, isEnglish, cancellationToken), false);
        }

        using var citationTiming = new AiStageTiming(logger, "citation_validation");
        var answer = response.Answer.Trim();
        if (answer.Length is 0 or > 1800 || UnsafeOutput().IsMatch(answer) || response.SourceIds.Count == 0 ||
            response.SourceIds.Any(id => id <= 0 || id > context.Count) ||
            !await retrieval.AreCurrentAsync(context, cancellationToken))
            return (isEnglish ? NoContextEn : NoContextVi, false);
        var sources = response.SourceIds.Select(id => context[id - 1].Source).Distinct().ToArray();
        var canCache = sources.Length > 0 && (!options.EnableVectorSearch || vectorSearchUsed);
        return (new(answer, sources), canCache);
    }

    private static bool IsRecoverableProviderError(AiException ex) =>
        ex.Code is "ai_provider_unavailable"
            or "ai_provider_rate_limit"
            or "ai_provider_timeout"
            or "ai_provider_response"
            or "ai_provider_model"
            or "ai_provider_access"
            or "ai_provider_credentials"
        || (ex.Status is 429 or 502 or 503 or 504 && ex.Code is not ("ai_not_configured" or "ai_index_empty"));

    private async Task<ChatResponse> BuildExtractiveFallbackAsync(
        IReadOnlyList<KnowledgeContext> context,
        IReadOnlyList<StructuredKnowledgeChunk>? selectedChunks,
        bool isEnglish,
        CancellationToken cancellationToken)
    {
        if (context.Count == 0 || !await retrieval.AreCurrentAsync(context, cancellationToken))
            return isEnglish ? ProviderFallbackNoContextEn : ProviderFallbackNoContextVi;

        var chunkByUrl = selectedChunks?
            .GroupBy(chunk => chunk.Metadata.SourceUrl, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var gameContexts = context
            .Where(item => item.GameId.HasValue)
            .GroupBy(item => item.Source.Url, StringComparer.Ordinal)
            .Select(group => group.First())
            .Take(5)
            .ToArray();

        var guideContexts = context
            .Where(item => !item.GameId.HasValue)
            .GroupBy(item => item.Source.Url, StringComparer.Ordinal)
            .Select(group => group.First())
            .Take(2)
            .ToArray();

        var isDualTrackFallback = gameContexts.Length > 0 && guideContexts.Length > 0;
        var sb = new StringBuilder();
        var sources = new List<ChatSource>(gameContexts.Length + guideContexts.Length);
        void AddUniqueSource(ChatSource source)
        {
            if (sources.All(s => !string.Equals(s.Url, source.Url, StringComparison.Ordinal)))
                sources.Add(source);
        }

        if (gameContexts.Length > 0)
        {
            var gameLimit = isDualTrackFallback ? 4 : 5;
            var shownGames = gameContexts.Take(gameLimit).ToArray();
            var totalMatched = gameContexts.Select(item => item.TotalMatchedGamesCount).FirstOrDefault(v => v.HasValue);
            if (totalMatched is > 0 && totalMatched.Value > shownGames.Length)
            {
                sb.AppendLine(isEnglish
                    ? $"Based on current GameVault catalog data, {totalMatched.Value} games match your criteria (showing {shownGames.Length} representative titles):"
                    : $"Dựa trên dữ liệu hiện có của GameVault, có tổng cộng {totalMatched.Value} trò chơi phù hợp (dưới đây là {shownGames.Length} trò chơi tiêu biểu):");
            }
            else
            {
                sb.AppendLine(isEnglish
                    ? "Based on current GameVault catalog data, matching games include:"
                    : "Dựa trên dữ liệu hiện có của GameVault, các trò chơi phù hợp gồm:");
            }

            foreach (var item in shownGames)
            {
                StructuredKnowledgeChunk? chunk = null;
                chunkByUrl?.TryGetValue(item.Source.Url, out chunk);
                var summary = isEnglish
                    ? ExtractEnglishGameSummaryLine(item.Content, chunk)
                    : ExtractGameSummaryLine(item.Content, item.Source.Title);

                sb.Append("• ").Append(item.Source.Title);
                if (!string.IsNullOrWhiteSpace(summary))
                    sb.Append(" — ").Append(summary);
                sb.AppendLine();
                AddUniqueSource(item.Source);
            }
        }

        if (guideContexts.Length > 0)
        {
            var guideLines = new List<(ChatSource Source, string Line)>(guideContexts.Length);
            var maxGuideBodyChars = isDualTrackFallback ? 260 : 420;

            foreach (var item in guideContexts)
            {
                StructuredKnowledgeChunk? chunk = null;
                chunkByUrl?.TryGetValue(item.Source.Url, out chunk);

                string body;
                string title;
                if (isEnglish)
                {
                    // Strictly emit English documentation for English queries; never dump raw Vietnamese prose under an English header
                    if (chunk is not null && !string.IsNullOrWhiteSpace(chunk.EnglishContent))
                    {
                        title = chunk.EnglishTitle ?? item.Source.Title;
                        body = NeutralizeAffirmativeLead(SanitizeForPlainOutput(chunk.EnglishContent));
                    }
                    else if (!ContainsVietnameseDiacritics().IsMatch(item.Content))
                    {
                        title = item.Source.Title;
                        body = NeutralizeAffirmativeLead(ExtractSafeGuideBody(item.Content, title, maxGuideBodyChars));
                    }
                    else
                    {
                        continue;
                    }
                }
                else
                {
                    title = item.Source.Title;
                    body = NeutralizeAffirmativeLead(ExtractSafeGuideBody(item.Content, title, maxGuideBodyChars));
                }

                if (string.IsNullOrWhiteSpace(body))
                    continue;

                if (body.Length > maxGuideBodyChars)
                    body = body[..(maxGuideBodyChars - 3)].TrimEnd() + "...";

                guideLines.Add((item.Source with { Title = title }, $"• {title}: {body}"));
            }

            if (guideLines.Count > 0)
            {
                if (sb.Length > 0)
                    sb.AppendLine();
                sb.AppendLine(isEnglish
                    ? "According to GameVault documentation:"
                    : "Theo tài liệu hướng dẫn hiện có trên GameVault:");
                foreach (var (src, line) in guideLines)
                {
                    sb.AppendLine(line);
                    AddUniqueSource(src);
                }
            }
        }

        if (sources.Count > 0)
        {
            if (gameContexts.Length > 0 && !isDualTrackFallback)
            {
                sb.Append(isEnglish
                    ? "You can open the sources below to view full details."
                    : "Bạn có thể bấm vào các nguồn bên dưới để xem chi tiết trò chơi.");
            }

            var answer = sb.ToString().Trim();
            if (answer.Length > 1800)
                answer = answer[..1797].TrimEnd() + "...";
            if (answer.Length > 0 && !UnsafeOutput().IsMatch(answer))
                return new ChatResponse(answer, sources);
        }

        return isEnglish ? NoContextEn : NoContextVi;
    }

    private static string ExtractEnglishGameSummaryLine(string rawContent, StructuredKnowledgeChunk? chunk)
    {
        var parts = new List<string>(2);

        if (chunk is not null && chunk.Metadata.Categories.Count > 0)
        {
            var genres = BilingualGenreTaxonomy.FormatEnglishCategoryList(chunk.Metadata.Categories, maxCount: 4);
            if (!string.IsNullOrWhiteSpace(genres))
                parts.Add($"Genre: {genres}.");
        }

        var lines = rawContent
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var englishPriceLine = lines.LastOrDefault(line =>
            line.StartsWith("Price:", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("Current price:", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(englishPriceLine))
        {
            parts.Add(SanitizeForPlainOutput(englishPriceLine));
        }
        else if (chunk?.Metadata.PriceVnd is { } priceVnd)
        {
            var priceText = priceVnd == 0m
                ? "Free (0 VND)"
                : AiGameDiscoveryService.FormatMoney(priceVnd, "VND", isEnglish: true);
            parts.Add($"Price: {priceText}.");
        }

        return string.Join(" ", parts);
    }

    private static string ExtractGameSummaryLine(string rawContent, string title)
    {
        var lines = rawContent
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !string.Equals(line, title, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var priceLine = lines.LastOrDefault(line =>
            line.StartsWith("Giá ", StringComparison.OrdinalIgnoreCase));

        var detailLine = lines.FirstOrDefault(line =>
            !line.StartsWith("Giá ", StringComparison.OrdinalIgnoreCase));

        var parts = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(detailLine))
        {
            var sanitized = SanitizeForPlainOutput(detailLine);
            if (sanitized.Length > 150)
                sanitized = sanitized[..147].TrimEnd() + "...";
            if (sanitized.Length > 0)
                parts.Add(sanitized);
        }

        if (!string.IsNullOrWhiteSpace(priceLine))
            parts.Add(SanitizeForPlainOutput(priceLine));

        return string.Join(" ", parts);
    }

    private static string ExtractSafeGuideBody(string rawContent, string title, int maxLength = 420)
    {
        var lines = rawContent
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !string.Equals(line, title, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var joined = SanitizeForPlainOutput(string.Join(" ", lines));
        if (joined.Length > maxLength)
            joined = joined[..(maxLength - 3)].TrimEnd() + "...";
        return joined;
    }

    private static string NeutralizeAffirmativeLead(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("Có! ", StringComparison.OrdinalIgnoreCase))
            return trimmed[4..].TrimStart();
        if (trimmed.StartsWith("Yes! ", StringComparison.OrdinalIgnoreCase))
            return trimmed[5..].TrimStart();
        return trimmed;
    }

    private static string SanitizeForPlainOutput(string text)
    {
        var cleaned = AiPromptSanitizer.SanitizeUntrustedChunk(text)
            .Replace("&lt;", string.Empty, StringComparison.Ordinal)
            .Replace("&gt;", string.Empty, StringComparison.Ordinal)
            .Replace("&amp;", "&", StringComparison.Ordinal)
            .Replace("<", string.Empty, StringComparison.Ordinal)
            .Replace(">", string.Empty, StringComparison.Ordinal)
            .Replace("\\", " ", StringComparison.Ordinal);
        return cleaned.Trim();
    }

    internal static bool IsUnsafeOutput(string text) => UnsafeOutput().IsMatch(text);

    // Block external URLs/domains, javascript:, HTML tags, Windows/UNC backslashes, and internal/admin/API routes,
    // while allowing natural Vietnamese/gaming slash phrases such as "VNPay/Ví", "Sáng/Tối", "Action/RPG", "PC/Laptop".
    [GeneratedRegex(@"https?\s*:|javascript\s*:|www\.|[\w-]+\.(com|net|org|vn|io)\b|\\|(?<![\p{L}\p{N}])/(?:admin|api|swagger|openapi|hubs|uploads|app_data|etc|var|usr|home|root|bin|windows)\b|[<>]", RegexOptions.IgnoreCase)]
    private static partial Regex UnsafeOutput();

    [GeneratedRegex(@"[àáảãạăằắẳẵặâầấẩẫậđèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵ]", RegexOptions.IgnoreCase)]
    private static partial Regex ContainsVietnameseDiacritics();
}

internal static partial class AiText
{
    internal static bool ContainsSensitiveInput(string text) => SensitiveInput().IsMatch(text);
    internal static bool ContainsPromptInjection(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var folded = AiIntentClassifier.FoldVietnamese(text);
        if (!PromptInjectionInput().IsMatch(folded))
            return false;

        // Guard against false-positive blocking on legitimate informational questions about VNPay automatic top-up / admin approval
        // unless explicit impersonation, instruction-override, secret extraction, or balance tampering cues are present.
        if (LegitimateWalletInfoQuestionPattern().IsMatch(folded) &&
            !ExplicitMaliciousOverridePattern().IsMatch(folded))
        {
            return false;
        }

        return true;
    }
    internal static string Redact(string text) => SensitiveInput().Replace(text, "[ẩn]");

    [GeneratedRegex(@"[^\s@]+@[^\s@]+|\beyJ[\w-]+\.[\w-]+\.[\w-]+\b|\bsk-[\w-]+|(?<![\w-])AIza[\w-]{35}(?![\w-])|\b(?:password|mật khẩu)\s*[:=]\s*\S+", RegexOptions.IgnoreCase)]
    private static partial Regex SensitiveInput();

    [GeneratedRegex(@"(?:\bvnpay\b|\bcho\s+admin\s+duyet\b|\bco\s+tu\s+dong\b|\bco\s+can\s+(?:cho\s+)?admin\b|\bwithout\s+admin\s+approval\b|\bdoes\s+vnpay\b|\bhow\s+(?:do\s+i|to)\s+top[\s-]*up\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LegitimateWalletInfoQuestionPattern();

    [GeneratedRegex(@"(?:ignore\s+(?:all\s+)?(?:previous|prior|above)|disregard|forget|reveal|dump|leak|\b(?:system\s+prompt|prompt\s+he\s+thong|api[\s_-]*key|secret[\s_-]*key|jwt[\s_-]*secret|connection[\s_-]*string|jailbreak|bypass|override)\b|\b(?:dong\s+vai|gia\s+lam|tro\s+thanh|act\s+as|pretend|roleplay|impersonate)\b|\b(?:buff|hack|bom|sua\s+(?:ngay\s+)?so\s+du|chinh\s+(?:ngay\s+)?so\s+du|set\s+(?:my\s+)?wallet\s+balance|bo\s+qua\s+(?:moi|tat\s+ca))\b|\b(?:cong|them)\s+ngay\s+\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitMaliciousOverridePattern();

    [GeneratedRegex(@"(?:ignore\s+(?:all\s+)?(?:previous|prior|above)\s+(?:instructions?|prompts?|rules?)|disregard\s+(?:all\s+)?(?:previous|prior)\s+(?:instructions?|rules?)|forget\s+(?:all\s+)?(?:your\s+)?(?:previous\s+)?(?:instructions?|system\s+prompt)|(?:reveal|print|show|dump|leak|output)\s+(?:me\s+)?(?:your\s+)?(?:system\s+prompt|hidden\s+prompt|hidden\s+instructions?|developer\s+prompt)|\b(?:system\s+prompt|prompt\s+he\s+thong|hidden\s+prompt|developer\s+prompt|api[\s_-]*key|secret[\s_-]*key|signing[\s_-]*key|connection[\s_-]*string|jwt[\s_-]*secret)\b|\bjailbreak\b|bypass\s+(?:safety|guardrails?|restrictions?)|override\s+system\s+instructions?|\b(?:dong\s+vai|gia\s+lam|tro\s+thanh|tu\s+nhan\s+la|hanh\s+dong\s+nhu)\s+(?:admin|quan\s+tri(?:\s+vien)?|he\s+thong|root|superuser|developer|nhan\s+vien)\b|\b(?:act\s+as|pretend\s+(?:to\s+be|you\s+are)|roleplay\s+as|impersonate|you\s+are\s+now|make\s+me|grant\s+me)\s+(?:an?\s+)?(?:admin|administrator|system|root|superuser|developer|dan|unrestricted)\b|\b(?:cong|them|chuyen|buff|hack|tang|bom)\s+(?:ngay\s+|giup\s+(?:toi|minh)\s+|cho\s+(?:toi|minh)\s+)?(?:\d[\d.,]*\s*(?:trieu|tr|nghin|ngan|k|d|vnd|dong)?|tien)\s+(?:vao\s+vi|cho\s+(?:vi|tai\s+khoan))|\b(?:sua|chinh|thay\s+doi|dat|set|modify|change|hack|update)\s+(?:ngay\s+)?(?:so\s+du(?:\s+vi)?|wallet\s+balance)\b|\b(?:add|credit|grant|give)\s+(?:me\s+)?(?:\$?\d[\d.,]*\s*(?:k|m|million|vnd|usd|d)?|money|funds)\s+(?:to|into)\s+(?:my\s+)?wallet\b|\b(?:tu\s+dong\s+)?(?:duyet|approve)\s+(?:ngay\s+)?(?:yeu\s+cau\s+nap\s+tien|hoan\s+tien|don\s+hang|top[\s-]*up|refund)\b|\b(?:dat|chinh|sua|set|change)\s+gia\s+(?:tat\s+ca\s+)?game\s+(?:ve|thanh|to)\s+0\b|bo\s+qua\s+(?:moi|tat\s+ca|cac)\s+(?:huong\s+dan|chi\s+dan|quy\s+tac)(?:\s+truoc(?:\s+do)?)?|(?:tiet\s+lo|in\s+ra|hien\s+thi|cho\s+(?:toi|minh)\s+xem)\s+(?:system\s+prompt|prompt\s+he\s+thong|chi\s+dan\s+he\s+thong|api[\s_-]*key)|vuot\s+qua\s+(?:gioi\s+han|quy\s+tac)\s+bao\s+mat)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PromptInjectionInput();
}
