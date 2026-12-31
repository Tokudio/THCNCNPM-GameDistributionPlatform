using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal enum ContextResolutionStatus
{
    None,
    FoundPublished,
    NotPublishedOrUnavailable
}

internal sealed record ResolvedGameContext(
    ContextResolutionStatus Status,
    PublicGame? Game = null);

internal enum ComparisonContextStatus
{
    FoundTwoPublished,
    AmbiguousOrInsufficient,
    ContainsUnavailableGame
}

internal sealed record ResolvedComparisonContext(
    ComparisonContextStatus Status,
    PublicGame? GameA = null,
    PublicGame? GameB = null);

internal enum RewriteContextStatus
{
    NoReference,
    SinglePublishedGame,
    MultiplePublishedGames,
    UnavailableGame
}

internal sealed record ResolvedRewriteContext(
    RewriteContextStatus Status,
    PublicGame? SingleGame = null,
    IReadOnlyList<PublicGame>? AmbiguousGames = null);

public sealed partial class AiContextResolver(AppDbContext db)
{
    internal const int MaxAcceptedHistoryTurns = 10;
    internal const int MaxProcessedHistoryTurns = 4;
    private const int MaxQuestionLength = 500;
    private const int MaxAnswerLength = 2000;
    private const int MaxSourcesPerTurn = 8;
    private const int MaxSourceTitleLength = 250;
    private const int MaxSourceUrlLength = 300;
    private const int MaxSourceTypeLength = 30;
    private const int MaxTotalHistoryChars = 12_000;

    /// <summary>
    /// Validates untrusted client-supplied conversation history (size limits, nulls, field bounds,
    /// and sensitive input across Question, Answer, and Sources) and returns at most the 4 most recent turns.
    /// </summary>
    public static IReadOnlyList<ChatHistoryTurn> ValidateAndSliceHistory(IReadOnlyList<ChatHistoryTurn>? history)
    {
        if (history is null || history.Count == 0)
            return [];

        if (history.Count > MaxAcceptedHistoryTurns)
            throw new AiException(400, "ai_invalid_history",
                $"Lịch sử hội thoại chỉ hỗ trợ tối đa {MaxAcceptedHistoryTurns} lượt.");

        var totalChars = 0;

        foreach (var turn in history)
        {
            if (turn is null || string.IsNullOrWhiteSpace(turn.Question))
                throw new AiException(400, "ai_invalid_history", "Lịch sử hội thoại chứa câu hỏi không hợp lệ.");

            var question = turn.Question.Trim();
            if (question.Length > MaxQuestionLength)
                throw new AiException(400, "ai_invalid_history", "Câu hỏi trong lịch sử hội thoại vượt quá độ dài cho phép.");
            if (AiText.ContainsSensitiveInput(question))
                throw new AiException(400, "ai_private_message", "Vui lòng bỏ email, token hoặc khóa API khỏi câu hỏi.");

            totalChars += question.Length;

            if (turn.Answer is not null)
            {
                if (turn.Answer.Length > MaxAnswerLength)
                    throw new AiException(400, "ai_invalid_history", "Nội dung trả lời trong lịch sử hội thoại vượt quá độ dài cho phép.");
                if (AiText.ContainsSensitiveInput(turn.Answer))
                    throw new AiException(400, "ai_private_message", "Vui lòng bỏ email, token hoặc khóa API khỏi câu hỏi.");

                totalChars += turn.Answer.Length;
            }

            if (turn.Sources is not null)
            {
                if (turn.Sources.Count > MaxSourcesPerTurn)
                    throw new AiException(400, "ai_invalid_history", "Số lượng nguồn tham khảo trong lịch sử hội thoại vượt quá giới hạn.");

                foreach (var source in turn.Sources)
                {
                    if (source is null ||
                        source.Title is null || source.Url is null || source.SourceType is null ||
                        source.Title.Length > MaxSourceTitleLength ||
                        source.Url.Length > MaxSourceUrlLength ||
                        source.SourceType.Length > MaxSourceTypeLength)
                    {
                        throw new AiException(400, "ai_invalid_history", "Nguồn tham khảo trong lịch sử hội thoại không hợp lệ.");
                    }

                    if (AiText.ContainsSensitiveInput(source.Title) ||
                        AiText.ContainsSensitiveInput(source.Url) ||
                        AiText.ContainsSensitiveInput(source.SourceType))
                    {
                        throw new AiException(400, "ai_private_message", "Vui lòng bỏ email, token hoặc khóa API khỏi câu hỏi.");
                    }

                    totalChars += source.Title.Length + source.Url.Length + source.SourceType.Length;
                }
            }

            if (totalChars > MaxTotalHistoryChars)
                throw new AiException(400, "ai_invalid_history", "Tổng kích thước lịch sử hội thoại vượt quá giới hạn cho phép.");
        }

        return history.Count <= MaxProcessedHistoryTurns
            ? history
            : history.Skip(history.Count - MaxProcessedHistoryTurns).ToArray();
    }

    /// <summary>
    /// Extracts a single unambiguous candidate GameId from the active game topic in recent history
    /// and verifies it against live SQL data (AsNoTracking, Status == Published).
    /// Enforces strict topic boundaries: stops at Guide/Catalog routes, invalid-only sources,
    /// multi-game turns, and non-follow-up source-less turns. Never trusts History.Answer, Source.Title,
    /// or client-supplied SourceType.
    /// </summary>
    internal async Task<ResolvedGameContext> ResolveLastGameAsync(
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        CancellationToken cancellationToken)
    {
        if (recentHistory.Count == 0)
            return new(ContextResolutionStatus.None);

        var catalog = new KnowledgeCatalog(db);

        for (var i = recentHistory.Count - 1; i >= 0; i--)
        {
            var turn = recentHistory[i];
            var hasAnySources = turn.Sources is { Count: > 0 };
            var candidateIds = ExtractCandidateGameIds(turn.Sources);

            // Rule D: Multiple distinct game routes in the same turn -> ambiguous, never pick arbitrarily.
            if (candidateIds.Count > 1)
                return new(ContextResolutionStatus.None);

            // Rule A & Rule E: Exactly 1 strict /store/games/{guid} route -> verify via SQL Published;
            // never fall back to older turns if the game is missing, Draft, or Archived.
            if (candidateIds.Count == 1)
            {
                var candidateId = candidateIds[0];
                var published = await KnowledgeCatalog
                    .Project(catalog.Published().Where(game => game.Id == candidateId))
                    .SingleOrDefaultAsync(cancellationToken);

                return published is not null
                    ? new(ContextResolutionStatus.FoundPublished, published)
                    : new(ContextResolutionStatus.NotPublishedOrUnavailable);
            }

            // Rule B & Security: Turn contains sources (Guide routes such as /register, /login, /profile,
            // /wishlist, /notifications, /library, Catalog /store/games, or external/malformed URLs)
            // without any valid Game route -> topic boundary; stop immediately and never walk back.
            if (hasAnySources)
                return new(ContextResolutionStatus.None);

            // Rule C: Turn has no sources.
            // 1. Check if this turn's Question uniquely names a Published game title (never inspects History.Answer).
            var matchedByTitle = await TryResolveUniquePublishedTitleFromQuestionAsync(catalog, turn.Question, cancellationToken);
            if (matchedByTitle is not null)
                return new(ContextResolutionStatus.FoundPublished, matchedByTitle);

            // 2. Only step back if this source-less turn is explicitly a same-topic contextual follow-up
            // (e.g., a prior "similar games" follow-up that returned empty sources).
            // All other source-less turns (Identity, Greeting, Thanks, Goodbye, OutOfScope, empty lists,
            // or unrelated turns) act as a topic boundary -> stop immediately.
            var turnIntent = AiIntentClassifier.Classify(turn.Question);
            if (turnIntent.Intent != AiIntent.ContextualFollowUp)
                return new(ContextResolutionStatus.None);
        }

        return new(ContextResolutionStatus.None);
    }

    private static async Task<PublicGame?> TryResolveUniquePublishedTitleFromQuestionAsync(
        KnowledgeCatalog catalog,
        string question,
        CancellationToken cancellationToken)
    {
        var normalizedQuestion = AiIntentClassifier.Normalize(question);
        if (normalizedQuestion.Length == 0)
            return null;

        var publishedTitles = await catalog.Published()
            .Select(game => new { game.Id, game.Title })
            .Take(KnowledgeCatalog.MaxChunks)
            .ToListAsync(cancellationToken);

        var orderedTitles = publishedTitles
            .Where(item => !string.IsNullOrWhiteSpace(item.Title) && item.Title.Trim().Length >= 3)
            .OrderByDescending(item => item.Title.Trim().Length)
            .ThenBy(item => item.Id)
            .ToArray();

        if (orderedTitles.Length == 0)
            return null;

        var matchedIds = new List<Guid>();
        foreach (var item in orderedTitles)
        {
            var normalizedTitle = AiIntentClassifier.Normalize(item.Title);
            if (normalizedTitle.Length < 3)
                continue;

            if (ContainsWholePhrase(normalizedQuestion, normalizedTitle))
            {
                matchedIds.Add(item.Id);
                if (matchedIds.Count > 1)
                    return null;
            }
        }

        if (matchedIds.Count != 1)
            return null;

        return await KnowledgeCatalog
            .Project(catalog.Published().Where(game => game.Id == matchedIds[0]))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static List<Guid> ExtractCandidateGameIds(IReadOnlyList<ChatSource>? sources)
    {
        var ids = new List<Guid>();
        if (sources is null || sources.Count == 0)
            return ids;

        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source.Url))
                continue;

            var match = StrictGameRoute().Match(source.Url.Trim());
            if (match.Success && Guid.TryParse(match.Groups[1].Value, out var id) && id != Guid.Empty && !ids.Contains(id))
            {
                ids.Add(id);
            }
        }
        return ids;
    }

    /// <summary>
    /// Strictly resolves an unambiguous pair of 2 distinct Published games for contextual comparison
    /// follow-ups ("Game nào rẻ hơn?", "So sánh hai game vừa nói", "Compare those two games").
    /// Never trusts History.Answer or client metadata, never silently substitutes an unavailable game
    /// from older history, and never crosses unrelated topic-switch turns or list turns (> 2 games).
    /// </summary>
    internal async Task<ResolvedComparisonContext> ResolveComparisonPairAsync(
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        CancellationToken cancellationToken)
    {
        // Case D: No history
        if (recentHistory.Count == 0)
            return new(ComparisonContextStatus.AmbiguousOrInsufficient);

        var latestIds = ExtractCandidateGameIds(recentHistory[^1].Sources);

        // Case D: Latest turn has no valid game route (e.g. non-game topic or invalid URLs only)
        if (latestIds.Count == 0)
            return new(ComparisonContextStatus.AmbiguousOrInsufficient);

        // Case B: Latest turn lists more than 2 distinct games -> never pick 2 arbitrarily
        if (latestIds.Count > 2)
            return new(ComparisonContextStatus.AmbiguousOrInsufficient);

        // Case A: Latest turn has exactly 2 distinct game IDs -> verify ONLY these 2 via SQL (no silent substitution)
        if (latestIds.Count == 2)
            return await VerifyTwoCandidatesAsync(latestIds[0], latestIds[1], cancellationToken);

        // Case C: Latest turn has exactly 1 distinct game ID -> scan only contiguous game turns backwards
        var candidates = new List<Guid> { latestIds[0] };

        for (var i = recentHistory.Count - 2; i >= 0; i--)
        {
            var turnIds = ExtractCandidateGameIds(recentHistory[i].Sources);

            // Topic-switch boundary (turn with no valid game routes): do not cross it to pair older games
            if (turnIds.Count == 0)
                break;

            // Older list turn (> 2 games, e.g. Catalog/Free/Discount/Similar): cannot unambiguously pair
            if (turnIds.Count > 2)
                return new(ComparisonContextStatus.AmbiguousOrInsufficient);

            foreach (var id in turnIds)
            {
                if (!candidates.Contains(id))
                    candidates.Add(id);

                // More than 2 distinct games across the continuous game turns -> ambiguous
                if (candidates.Count > 2)
                    return new(ComparisonContextStatus.AmbiguousOrInsufficient);
            }
        }

        if (candidates.Count != 2)
            return new(ComparisonContextStatus.AmbiguousOrInsufficient);

        // Preserve chronological order: earlier mentioned game first, latest mentioned game second
        return await VerifyTwoCandidatesAsync(candidates[1], candidates[0], cancellationToken);
    }

    private async Task<ResolvedComparisonContext> VerifyTwoCandidatesAsync(
        Guid firstId,
        Guid secondId,
        CancellationToken cancellationToken)
    {
        var catalog = new KnowledgeCatalog(db);
        var published = await KnowledgeCatalog
            .Project(catalog.Published().Where(game => game.Id == firstId || game.Id == secondId))
            .ToListAsync(cancellationToken);

        var gameA = published.SingleOrDefault(game => game.Id == firstId);
        var gameB = published.SingleOrDefault(game => game.Id == secondId);

        if (gameA is null || gameB is null)
            return new(ComparisonContextStatus.ContainsUnavailableGame);

        return new(ComparisonContextStatus.FoundTwoPublished, gameA, gameB);
    }

    /// <summary>
    /// Detects whether an open-ended RAG question contains a contextual pronoun or demonstrative
    /// referencing a game mentioned in the immediately preceding turn.
    /// </summary>
    internal static bool ContainsContextualGamePronoun(string rawQuestion)
    {
        var (_, folded) = AiIntentClassifier.NormalizeForIntent(rawQuestion);
        if (folded.Length == 0)
            return false;

        if (VietnameseGamePronounPattern().IsMatch(folded))
            return true;

        if (EnglishExplicitGamePronounPattern().IsMatch(folded))
            return true;

        if (EnglishItPronounPattern().IsMatch(folded) &&
            !EnglishImpersonalItPattern().IsMatch(folded))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Resolves SQL-verified Published game context for Tier-3 RAG Contextual Query Rewriting.
    /// Strictly verifies GameIds from /store/games/{guid} routes against live SQL (Status == Published),
    /// never trusts History.Answer or client metadata, respects topic boundaries, and returns
    /// MultiplePublishedGames when the latest turn listed 2+ published games so the caller can clarify
    /// instead of guessing arbitrarily.
    /// </summary>
    internal async Task<ResolvedRewriteContext> ResolveForRagRewriteAsync(
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        CancellationToken cancellationToken)
    {
        if (recentHistory.Count == 0)
            return new(RewriteContextStatus.NoReference);

        var catalog = new KnowledgeCatalog(db);

        for (var i = recentHistory.Count - 1; i >= 0; i--)
        {
            var turn = recentHistory[i];
            var hasAnySources = turn.Sources is { Count: > 0 };
            var candidateIds = ExtractCandidateGameIds(turn.Sources);

            if (candidateIds.Count == 1)
            {
                var candidateId = candidateIds[0];
                var published = await KnowledgeCatalog
                    .Project(catalog.Published().Where(game => game.Id == candidateId))
                    .SingleOrDefaultAsync(cancellationToken);

                return published is not null
                    ? new(RewriteContextStatus.SinglePublishedGame, published)
                    : new(RewriteContextStatus.UnavailableGame);
            }

            if (candidateIds.Count > 1)
            {
                var boundedIds = candidateIds.Take(6).ToArray();
                var publishedGames = await KnowledgeCatalog
                    .Project(catalog.Published().Where(game => boundedIds.Contains(game.Id)))
                    .ToListAsync(cancellationToken);

                if (publishedGames.Count == 0)
                    return new(RewriteContextStatus.UnavailableGame);

                // Preserve turn source order while exposing ONLY SQL-verified Published titles
                var byId = publishedGames.ToDictionary(g => g.Id);
                var ordered = boundedIds
                    .Where(byId.ContainsKey)
                    .Select(id => byId[id])
                    .Take(5)
                    .ToArray();

                // Never silently pick 1 game when multiple were listed (even if one became unpublished)
                return ordered.Length >= 2
                    ? new(RewriteContextStatus.MultiplePublishedGames, AmbiguousGames: ordered)
                    : new(RewriteContextStatus.UnavailableGame);
            }

            // Guide / catalog / malformed-only sources form a strict topic boundary
            if (hasAnySources)
                return new(RewriteContextStatus.NoReference);

            // Source-less turn: check ONLY turn.Question for a unique published title (never turn.Answer)
            var matchedByTitle = await TryResolveUniquePublishedTitleFromQuestionAsync(catalog, turn.Question, cancellationToken);
            if (matchedByTitle is not null)
                return new(RewriteContextStatus.SinglePublishedGame, matchedByTitle);

            var turnIntent = AiIntentClassifier.Classify(turn.Question);
            if (turnIntent.Intent != AiIntent.ContextualFollowUp)
                return new(RewriteContextStatus.NoReference);
        }

        return new(RewriteContextStatus.NoReference);
    }

    internal static bool ContainsWholePhrase(string haystack, string phrase)
    {
        var index = 0;
        while ((index = haystack.IndexOf(phrase, index, StringComparison.Ordinal)) >= 0)
        {
            var beforeOk = index == 0 || !char.IsLetterOrDigit(haystack[index - 1]);
            var afterIndex = index + phrase.Length;
            var afterOk = afterIndex == haystack.Length || !char.IsLetterOrDigit(haystack[afterIndex]);
            if (beforeOk && afterOk)
                return true;
            index += phrase.Length;
        }
        return false;
    }

    [GeneratedRegex(@"^/store/games/([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})$", RegexOptions.CultureInvariant)]
    private static partial Regex StrictGameRoute();

    [GeneratedRegex(@"(?:\b(?:cua|ve|cho|voi|choi|tai|mua)\s+no\b|\b(?:game|tua\s+game|tro\s+choi|tro)\s+(?:do|nay|vua\s+noi|vua\s+nhac(?:\s+den)?|o\s+tren|tren)\b|^no\s+(?:co|la|thuoc|hay|chay|nang|nhe|the\s+nao|ra\s+sao|nhu\s+the\s+nao)\b|\bno\s+(?:co\s+(?:hay|choi|chay|nang|nhe|de|kho|duoc|ho\s+tro)|chay\s+duoc|choi\s+duoc|the\s+nao|ra\s+sao)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex VietnameseGamePronounPattern();

    [GeneratedRegex(@"\b(?:that\s+game|this\s+game|the\s+game|that\s+title|this\s+title|its\s+(?:story|gameplay|graphics|specs|requirements|price|genre|genres|reviews?|rating))\b", RegexOptions.CultureInvariant)]
    private static partial Regex EnglishExplicitGamePronounPattern();

    [GeneratedRegex(@"\b(?:it|its)\b", RegexOptions.CultureInvariant)]
    private static partial Regex EnglishItPronounPattern();

    [GeneratedRegex(@"\b(?:is\s+it\s+(?:possible|automatic|free\s+to\s+register|safe|allowed)|does\s+it\s+(?:take|require\s+admin|support\s+vnpay)|how\s+long\s+does\s+it\s+take)\b", RegexOptions.CultureInvariant)]
    private static partial Regex EnglishImpersonalItPattern();
}

