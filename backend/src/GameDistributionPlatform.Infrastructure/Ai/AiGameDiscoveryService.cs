using System.Globalization;
using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Application.Orders;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Ai;

public sealed partial class AiGameDiscoveryService(
    AppDbContext db,
    AiContextResolver resolver,
    ILogger<AiGameDiscoveryService>? logger = null) : IAiGameDiscoveryService
{
    private const int MaxSimilarGames = 4;
    private const int MaxListedGames = 12;
    private const int MaxAmbiguousSuggestions = 4;
    private const int MaxDirectDescriptionChars = 260;
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    private static readonly ChatResponse NoContextVi = new(
        "Xin lỗi, mình chưa tìm thấy thông tin phù hợp trong dữ liệu GameVault.", []);

    private static readonly ChatResponse NoContextEn = new(
        "Sorry, I couldn't find matching information in the current GameVault catalog.", []);

    private static readonly ChatResponse AskWhichGameVi = new(
        "Bạn đang muốn hỏi về tựa game nào trên GameVault? Hãy cho mình biết tên game để mình kiểm tra thông tin hiện tại giúp bạn nhé.", []);

    private static readonly ChatResponse AskWhichGameEn = new(
        "Which game on GameVault are you asking about? Please share the game title so I can check its current details for you.", []);

    private static readonly ChatResponse UnavailableVi = new(
        "Hiện tại tựa game được nhắc đến không còn khả dụng hoặc chưa được phát hành trên GameVault Store. Bạn có thể khám phá các game đang phát hành khác trong Store.", []);

    private static readonly ChatResponse UnavailableEn = new(
        "That game is currently unavailable or not published on the GameVault Store. You can browse other published games in the Store.", []);

    private enum TitleMatchStatus { NotFound, Unique, Ambiguous }
    private sealed record TitleLookupResult(TitleMatchStatus Status, PublicGame? Game = null, IReadOnlyList<string>? Candidates = null);

    public async Task<ChatResponse?> AnswerContextualFollowUpAsync(
        ContextualFollowUpKind kind,
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        bool isEnglish,
        CancellationToken cancellationToken)
    {
        ResolvedGameContext resolved;
        using (new AiStageTiming(logger, "context_resolution"))
            resolved = await resolver.ResolveLastGameAsync(recentHistory, cancellationToken);

        if (resolved.Status == ContextResolutionStatus.NotPublishedOrUnavailable)
            return isEnglish ? UnavailableEn : UnavailableVi;

        if (resolved.Status == ContextResolutionStatus.None || resolved.Game is null)
            return isEnglish ? AskWhichGameEn : AskWhichGameVi;

        var game = resolved.Game;
        var verifiedSource = BuildVerifiedGameSource(game);
        if (verifiedSource is null)
            return isEnglish ? NoContextEn : NoContextVi;

        using var timing = new AiStageTiming(logger, "sql_contextual_followup");
        var title = verifiedSource.Title;
        var finalPrice = OrderPricing.Total(game.Price, game.DiscountPercent);

        return kind switch
        {
            ContextualFollowUpKind.Price => BuildValidatedResponse(
                FormatPriceAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            ContextualFollowUpKind.IsFree => BuildValidatedResponse(
                FormatIsFreeAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            ContextualFollowUpKind.Categories => BuildValidatedResponse(
                FormatCategoriesAnswer(title, game, isEnglish), [verifiedSource], isEnglish),

            ContextualFollowUpKind.Availability => BuildValidatedResponse(
                FormatAvailabilityAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            ContextualFollowUpKind.HowToBuy => BuildValidatedResponse(
                FormatHowToBuyAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            ContextualFollowUpKind.SimilarGames => await AnswerSimilarGamesAsync(game, title, isEnglish, cancellationToken),

            _ => isEnglish ? NoContextEn : NoContextVi
        };
    }

    public async Task<ChatResponse?> AnswerStandaloneDiscoveryAsync(
        StandaloneDiscoveryKind kind,
        string question,
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        bool isEnglish,
        CancellationToken cancellationToken)
    {
        using var timing = new AiStageTiming(logger, "sql_standalone_discovery");
        return kind switch
        {
            StandaloneDiscoveryKind.FreeGames => await AnswerFreeGamesAsync(isEnglish, cancellationToken),
            StandaloneDiscoveryKind.DiscountedGames => await AnswerDiscountedGamesAsync(isEnglish, cancellationToken),
            StandaloneDiscoveryKind.PublishedCatalogList => await AnswerPublishedCatalogAsync(isEnglish, cancellationToken),
            StandaloneDiscoveryKind.DirectGamePrice or
            StandaloneDiscoveryKind.DirectGameIsFree or
            StandaloneDiscoveryKind.DirectGameAvailability or
            StandaloneDiscoveryKind.DirectGameInfo => await AnswerDirectGameLookupAsync(kind, question, isEnglish, cancellationToken),
            StandaloneDiscoveryKind.CompareTwoGames => await AnswerCompareTwoGamesAsync(question, recentHistory, isEnglish, cancellationToken),
            _ => null
        };
    }

    private async Task<ChatResponse> AnswerFreeGamesAsync(bool isEnglish, CancellationToken cancellationToken)
    {
        var published = await LoadPublishedBoundedAsync(cancellationToken);
        var freeGames = published
            .Select(game => (Game: game, FinalPrice: OrderPricing.Total(game.Price, game.DiscountPercent)))
            .Where(item => item.FinalPrice == 0)
            .OrderBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Game.Id)
            .ToArray();

        if (freeGames.Length == 0)
        {
            var empty = isEnglish
                ? "There are currently no free published games on the GameVault Store."
                : "Hiện tại chưa có game miễn phí nào đang phát hành trên GameVault Store.";
            return BuildValidatedResponse(empty, [], isEnglish);
        }

        var shown = freeGames.Take(MaxListedGames).ToArray();
        var descriptions = new List<string>(shown.Length);
        var sources = new List<ChatSource>(shown.Length);

        foreach (var (game, _) in shown)
        {
            var source = BuildVerifiedGameSource(game);
            if (source is null) continue;

            var note = game.DiscountPercent == 100 && game.Price > 0
                ? (isEnglish
                    ? $"100% off from {FormatMoney(game.Price, game.Currency, isEnglish)}"
                    : $"giảm 100% từ {FormatMoney(game.Price, game.Currency, isEnglish)}")
                : (isEnglish ? "Free" : "Miễn phí");
            var catPart = game.Categories.Length > 0 ? $", {string.Join(", ", game.Categories)}" : string.Empty;
            descriptions.Add($"{source.Title} ({note}{catPart})");
            sources.Add(source);
        }

        if (sources.Count == 0)
            return isEnglish ? NoContextEn : NoContextVi;

        var moreNote = freeGames.Length > shown.Length
            ? (isEnglish
                ? $" Showing the first {shown.Length} of {freeGames.Length} free games."
                : $" Đang hiển thị {shown.Length} trong tổng số {freeGames.Length} game miễn phí.")
            : string.Empty;

        var answer = isEnglish
            ? $"Currently free published games on GameVault ({freeGames.Length}): {string.Join("; ", descriptions)}.{moreNote}"
            : $"Các game đang phát hành miễn phí trên GameVault ({freeGames.Length} game): {string.Join("; ", descriptions)}.{moreNote}";

        return BuildValidatedResponse(answer, sources, isEnglish);
    }

    private async Task<ChatResponse> AnswerDiscountedGamesAsync(bool isEnglish, CancellationToken cancellationToken)
    {
        var published = await LoadPublishedBoundedAsync(cancellationToken);
        var discounted = published
            .Where(game => game.DiscountPercent > 0 && game.Price > 0)
            .Select(game => (Game: game, FinalPrice: OrderPricing.Total(game.Price, game.DiscountPercent)))
            .OrderByDescending(item => item.Game.DiscountPercent)
            .ThenBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Game.Id)
            .ToArray();

        if (discounted.Length == 0)
        {
            var empty = isEnglish
                ? "There are currently no discounted published games on the GameVault Store."
                : "Hiện tại chưa có game nào đang giảm giá trên GameVault Store.";
            return BuildValidatedResponse(empty, [], isEnglish);
        }

        var shown = discounted.Take(MaxListedGames).ToArray();
        var descriptions = new List<string>(shown.Length);
        var sources = new List<ChatSource>(shown.Length);

        foreach (var (game, finalPrice) in shown)
        {
            var source = BuildVerifiedGameSource(game);
            if (source is null) continue;

            var priceDetail = isEnglish
                ? $"list price {FormatMoney(game.Price, game.Currency, isEnglish)}, {game.DiscountPercent}% off, now {FormatMoney(finalPrice, game.Currency, isEnglish)}"
                : $"giá gốc {FormatMoney(game.Price, game.Currency, isEnglish)}, giảm {game.DiscountPercent}%, còn {FormatMoney(finalPrice, game.Currency, isEnglish)}";
            descriptions.Add($"{source.Title} ({priceDetail})");
            sources.Add(source);
        }

        if (sources.Count == 0)
            return isEnglish ? NoContextEn : NoContextVi;

        var moreNote = discounted.Length > shown.Length
            ? (isEnglish
                ? $" Showing the top {shown.Length} of {discounted.Length} discounted games."
                : $" Đang hiển thị {shown.Length} trong tổng số {discounted.Length} game đang giảm giá.")
            : string.Empty;

        var answer = isEnglish
            ? $"Currently discounted published games on GameVault ({discounted.Length}): {string.Join("; ", descriptions)}.{moreNote}"
            : $"Các game đang phát hành có giảm giá trên GameVault ({discounted.Length} game): {string.Join("; ", descriptions)}.{moreNote}";

        return BuildValidatedResponse(answer, sources, isEnglish);
    }

    private async Task<ChatResponse> AnswerPublishedCatalogAsync(bool isEnglish, CancellationToken cancellationToken)
    {
        var catalog = new KnowledgeCatalog(db);
        var totalPublished = await catalog.Published().CountAsync(cancellationToken);

        if (totalPublished == 0)
        {
            var empty = isEnglish
                ? "There are currently no published games available on the GameVault Store."
                : "Hiện tại chưa có game nào đang được phát hành trên GameVault Store.";
            return BuildValidatedResponse(empty, [], isEnglish);
        }

        var shown = await KnowledgeCatalog
            .Project(catalog.Published().OrderBy(game => game.Title).ThenBy(game => game.Id).Take(MaxListedGames))
            .ToListAsync(cancellationToken);

        var descriptions = new List<string>(shown.Count);
        var sources = new List<ChatSource>(shown.Count);

        foreach (var game in shown)
        {
            var source = BuildVerifiedGameSource(game);
            if (source is null) continue;

            var finalPrice = OrderPricing.Total(game.Price, game.DiscountPercent);
            var priceText = finalPrice == 0
                ? (isEnglish ? "Free" : "Miễn phí")
                : FormatMoney(finalPrice, game.Currency, isEnglish);
            var catPart = game.Categories.Length > 0 ? $"{string.Join(", ", game.Categories)}, " : string.Empty;
            descriptions.Add($"{source.Title} ({catPart}{priceText})");
            sources.Add(source);
        }

        if (sources.Count == 0)
            return isEnglish ? NoContextEn : NoContextVi;

        var moreNote = totalPublished > shown.Count
            ? (isEnglish
                ? $" Showing the first {shown.Count} of {totalPublished} published games."
                : $" Đang hiển thị {shown.Count} trong tổng số {totalPublished} game đang phát hành.")
            : string.Empty;

        var answer = isEnglish
            ? $"GameVault currently has {totalPublished} published games: {string.Join("; ", descriptions)}.{moreNote}"
            : $"Cửa hàng GameVault hiện có {totalPublished} game đang phát hành: {string.Join("; ", descriptions)}.{moreNote}";

        return BuildValidatedResponse(answer, sources, isEnglish);
    }

    private async Task<ChatResponse> AnswerDirectGameLookupAsync(
        StandaloneDiscoveryKind kind,
        string question,
        bool isEnglish,
        CancellationToken cancellationToken)
    {
        if (!AiIntentClassifier.TryExtractDirectGameTitle(kind, question, out var rawTitle))
            return isEnglish ? AskWhichGameEn : AskWhichGameVi;

        var published = await LoadPublishedBoundedAsync(cancellationToken);
        var lookup = MatchPublishedTitle(published, rawTitle);

        if (lookup.Status == TitleMatchStatus.Ambiguous)
            return FormatAmbiguousResponse(rawTitle, lookup.Candidates ?? [], isEnglish);

        if (lookup.Status == TitleMatchStatus.NotFound || lookup.Game is null)
            return FormatGameNotFoundResponse(isEnglish);

        var game = lookup.Game;
        var verifiedSource = BuildVerifiedGameSource(game);
        if (verifiedSource is null)
            return isEnglish ? NoContextEn : NoContextVi;

        var title = verifiedSource.Title;
        var finalPrice = OrderPricing.Total(game.Price, game.DiscountPercent);

        return kind switch
        {
            StandaloneDiscoveryKind.DirectGamePrice => BuildValidatedResponse(
                FormatPriceAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            StandaloneDiscoveryKind.DirectGameIsFree => BuildValidatedResponse(
                FormatIsFreeAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            StandaloneDiscoveryKind.DirectGameAvailability => BuildValidatedResponse(
                FormatAvailabilityAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            StandaloneDiscoveryKind.DirectGameInfo => BuildValidatedResponse(
                FormatDirectInfoAnswer(title, game, finalPrice, isEnglish), [verifiedSource], isEnglish),

            _ => isEnglish ? NoContextEn : NoContextVi
        };
    }

    private async Task<ChatResponse> AnswerCompareTwoGamesAsync(
        string question,
        IReadOnlyList<ChatHistoryTurn> recentHistory,
        bool isEnglish,
        CancellationToken cancellationToken)
    {
        PublicGame gameA;
        PublicGame gameB;

        if (AiIntentClassifier.TryExtractCompareTitles(question, out var leftQuery, out var rightQuery))
        {
            var published = await LoadPublishedBoundedAsync(cancellationToken);
            var leftLookup = MatchPublishedTitle(published, leftQuery);
            if (leftLookup.Status == TitleMatchStatus.Ambiguous)
                return FormatAmbiguousResponse(leftQuery, leftLookup.Candidates ?? [], isEnglish);
            if (leftLookup.Status == TitleMatchStatus.NotFound || leftLookup.Game is null)
                return FormatCompareMissingGameResponse(isEnglish);

            var rightLookup = MatchPublishedTitle(published, rightQuery);
            if (rightLookup.Status == TitleMatchStatus.Ambiguous)
                return FormatAmbiguousResponse(rightQuery, rightLookup.Candidates ?? [], isEnglish);
            if (rightLookup.Status == TitleMatchStatus.NotFound || rightLookup.Game is null)
                return FormatCompareMissingGameResponse(isEnglish);

            gameA = leftLookup.Game;
            gameB = rightLookup.Game;
        }
        else
        {
            // Short comparison follow-up ("Game nào rẻ hơn?", "So sánh hai game vừa nói", "Compare those two games", ...):
            // Strictly resolve an unambiguous pair of 2 distinct Published games from recent history without silent substitution.
            var resolvedPair = await resolver.ResolveComparisonPairAsync(recentHistory, cancellationToken);
            if (resolvedPair.Status == ComparisonContextStatus.ContainsUnavailableGame)
            {
                var unavailable = isEnglish
                    ? "One of the games referenced in the recent conversation is currently unavailable or not published on the GameVault Store. Please specify the exact titles of two published games you would like to compare."
                    : "Một trong hai tựa game vừa nhắc đến hiện không còn khả dụng hoặc chưa được phát hành trên GameVault Store. Bạn vui lòng nêu rõ tên hai tựa game đang phát hành để mình so sánh nhé.";
                return BuildValidatedResponse(unavailable, [], isEnglish);
            }

            if (resolvedPair.Status != ComparisonContextStatus.FoundTwoPublished ||
                resolvedPair.GameA is null || resolvedPair.GameB is null)
            {
                var clarify = isEnglish
                    ? "I couldn't uniquely identify two specific published games from the recent conversation. Please specify the exact titles of two published games on GameVault that you would like me to compare."
                    : "Mình chưa xác định được chính xác hai tựa game cụ thể từ cuộc trò chuyện gần đây để so sánh. Bạn vui lòng nêu rõ tên hai tựa game đang phát hành trên GameVault nhé.";
                return BuildValidatedResponse(clarify, [], isEnglish);
            }

            gameA = resolvedPair.GameA;
            gameB = resolvedPair.GameB;
        }

        if (gameA.Id == gameB.Id)
        {
            var same = isEnglish
                ? "Both names refer to the same game. Please specify two different published games on GameVault to compare."
                : "Hai tên này đang trỏ đến cùng một tựa game. Bạn vui lòng chọn hai tựa game khác nhau trên GameVault để so sánh nhé.";
            return BuildValidatedResponse(same, [], isEnglish);
        }

        var sourceA = BuildVerifiedGameSource(gameA);
        var sourceB = BuildVerifiedGameSource(gameB);
        if (sourceA is null || sourceB is null)
            return isEnglish ? NoContextEn : NoContextVi;

        var priceA = OrderPricing.Total(gameA.Price, gameA.DiscountPercent);
        var priceB = OrderPricing.Total(gameB.Price, gameB.DiscountPercent);

        var summaryA = FormatComparisonSummary(sourceA.Title, gameA, priceA, isEnglish);
        var summaryB = FormatComparisonSummary(sourceB.Title, gameB, priceB, isEnglish);
        var diffSummary = FormatPriceComparison(sourceA.Title, priceA, gameA.Currency, sourceB.Title, priceB, gameB.Currency, isEnglish);

        var answer = isEnglish
            ? $"Comparison of current GameVault Store data: {summaryA}; {summaryB}. {diffSummary}"
            : $"So sánh theo dữ liệu hiện tại trên GameVault Store: {summaryA}; {summaryB}. {diffSummary}";

        return BuildValidatedResponse(answer, [sourceA, sourceB], isEnglish);
    }

    private async Task<List<PublicGame>> LoadPublishedBoundedAsync(CancellationToken cancellationToken)
    {
        var catalog = new KnowledgeCatalog(db);
        return await KnowledgeCatalog
            .Project(catalog.Published().OrderBy(game => game.Title).ThenBy(game => game.Id).Take(KnowledgeCatalog.MaxChunks))
            .ToListAsync(cancellationToken);
    }

    private static TitleLookupResult MatchPublishedTitle(IReadOnlyList<PublicGame> published, string rawQuery)
    {
        var normalizedQuery = AiIntentClassifier.Normalize(rawQuery);
        if (normalizedQuery.Length < 2)
            return new(TitleMatchStatus.NotFound);

        // 1. Exact normalized title match (case-insensitive)
        var exactMatches = published
            .Where(game => AiIntentClassifier.Normalize(game.Title) == normalizedQuery)
            .ToArray();

        if (exactMatches.Length == 1)
            return new(TitleMatchStatus.Unique, exactMatches[0]);
        if (exactMatches.Length > 1)
            return new(TitleMatchStatus.Ambiguous, Candidates: exactMatches.Select(g => g.Title).Distinct().Take(MaxAmbiguousSuggestions).ToArray());

        if (normalizedQuery.Length >= 3)
        {
            // 2. Whole-word prefix match (e.g., "tiny" -> "Tiny Tactics", "midnight" -> "Midnight Signal")
            var prefixMatches = published
                .Where(game =>
                {
                    var normalizedTitle = AiIntentClassifier.Normalize(game.Title);
                    return normalizedTitle.StartsWith(normalizedQuery + " ", StringComparison.Ordinal);
                })
                .ToArray();

            if (prefixMatches.Length == 1)
                return new(TitleMatchStatus.Unique, prefixMatches[0]);
            if (prefixMatches.Length > 1)
                return new(TitleMatchStatus.Ambiguous, Candidates: prefixMatches.Select(g => g.Title).Distinct().Take(MaxAmbiguousSuggestions).ToArray());

            // 3. Whole-phrase containment (strict word boundaries; reports Ambiguous if >1 game matches)
            var phraseMatches = published
                .Where(game => AiContextResolver.ContainsWholePhrase(AiIntentClassifier.Normalize(game.Title), normalizedQuery))
                .ToArray();

            if (phraseMatches.Length == 1)
                return new(TitleMatchStatus.Unique, phraseMatches[0]);
            if (phraseMatches.Length > 1)
                return new(TitleMatchStatus.Ambiguous, Candidates: phraseMatches.Select(g => g.Title).Distinct().Take(MaxAmbiguousSuggestions).ToArray());

            // 4. All query tokens match as whole words in the published title (multi-word shorthand)
            var tokens = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length >= 2 && tokens.All(token => token.Length >= 2))
            {
                var tokenMatches = published
                    .Where(game =>
                    {
                        var normalizedTitle = AiIntentClassifier.Normalize(game.Title);
                        return tokens.All(token => AiContextResolver.ContainsWholePhrase(normalizedTitle, token));
                    })
                    .ToArray();

                if (tokenMatches.Length == 1)
                    return new(TitleMatchStatus.Unique, tokenMatches[0]);
                if (tokenMatches.Length > 1)
                    return new(TitleMatchStatus.Ambiguous, Candidates: tokenMatches.Select(g => g.Title).Distinct().Take(MaxAmbiguousSuggestions).ToArray());
            }
        }

        return new(TitleMatchStatus.NotFound);
    }

    private static ChatResponse FormatAmbiguousResponse(string query, IReadOnlyList<string> candidates, bool isEnglish)
    {
        var safeNames = candidates
            .Select(name => AiText.Redact(name).Trim())
            .Where(name => name.Length > 0 && !RagChatService.IsUnsafeOutput(name))
            .Distinct()
            .Take(MaxAmbiguousSuggestions)
            .ToArray();

        var candidateText = safeNames.Length > 0
            ? (isEnglish
                ? $" Matching published titles include: {string.Join(", ", safeNames)}."
                : $" Các tựa game đang phát hành khớp gần nhất gồm: {string.Join(", ", safeNames)}.")
            : string.Empty;

        var answer = isEnglish
            ? $"Multiple published games on GameVault match your query.{candidateText} Please specify the exact game title."
            : $"Có nhiều tựa game đang phát hành trên GameVault phù hợp với tên bạn nhập.{candidateText} Bạn vui lòng nêu rõ tên đầy đủ của game nhé.";

        return BuildValidatedResponse(answer, [], isEnglish);
    }

    private static ChatResponse FormatGameNotFoundResponse(bool isEnglish)
    {
        var answer = isEnglish
            ? "I couldn't find a published game with that title on the GameVault Store. Please check the exact title or browse available games in the Store."
            : "Mình chưa tìm thấy tựa game đang phát hành nào khớp với tên này trên GameVault Store. Bạn vui lòng kiểm tra lại tên chính xác hoặc xem danh mục game trong Store nhé.";
        return BuildValidatedResponse(answer, [], isEnglish);
    }

    private static ChatResponse FormatCompareMissingGameResponse(bool isEnglish)
    {
        var answer = isEnglish
            ? "I couldn't uniquely identify both published games on the GameVault Store to compare. Please verify both exact game titles and try again."
            : "Mình chưa xác định được đầy đủ cả hai tựa game đang phát hành trên GameVault Store để so sánh. Bạn vui lòng kiểm tra lại tên chính xác của hai game nhé.";
        return BuildValidatedResponse(answer, [], isEnglish);
    }

    private async Task<ChatResponse> AnswerSimilarGamesAsync(
        PublicGame currentGame, string currentTitle, bool isEnglish, CancellationToken cancellationToken)
    {
        if (currentGame.Categories.Length == 0)
        {
            var noneText = isEnglish
                ? $"I couldn't find other similar games matching {currentTitle} in the current GameVault catalog."
                : $"Hiện tại mình chưa tìm thấy tựa game tương tự nào khác với {currentTitle} trên GameVault.";
            return BuildValidatedResponse(noneText, [], isEnglish);
        }

        var currentCategories = new HashSet<string>(currentGame.Categories, StringComparer.OrdinalIgnoreCase);
        var catalog = new KnowledgeCatalog(db);
        var others = await KnowledgeCatalog
            .Project(catalog.Published().Where(item => item.Id != currentGame.Id))
            .Take(KnowledgeCatalog.MaxChunks)
            .ToListAsync(cancellationToken);

        var matches = others
            .Select(candidate => (
                Game: candidate,
                SharedCategories: candidate.Categories.Where(cat => currentCategories.Contains(cat)).ToArray()))
            .Where(item => item.SharedCategories.Length > 0)
            .OrderByDescending(item => item.SharedCategories.Length)
            .ThenBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
            .Take(MaxSimilarGames)
            .ToArray();

        if (matches.Length == 0)
        {
            var noneText = isEnglish
                ? $"There are currently no other published games on GameVault sharing active categories with {currentTitle}."
                : $"Hiện chưa có tựa game đang phát hành nào khác cùng thể loại với {currentTitle} trên GameVault.";
            return BuildValidatedResponse(noneText, [], isEnglish);
        }

        var sources = new List<ChatSource>(matches.Length);
        var descriptions = new List<string>(matches.Length);

        foreach (var (candidate, shared) in matches)
        {
            var source = BuildVerifiedGameSource(candidate);
            if (source is null)
                continue;

            var price = OrderPricing.Total(candidate.Price, candidate.DiscountPercent);
            var priceText = price == 0
                ? (isEnglish ? "Free" : "Miễn phí")
                : FormatMoney(price, candidate.Currency, isEnglish);
            var sharedText = string.Join(", ", shared);

            descriptions.Add(isEnglish
                ? $"{source.Title} ({sharedText}, {priceText})"
                : $"{source.Title} (thể loại {sharedText}, {priceText})");
            sources.Add(source);
        }

        if (sources.Count == 0)
            return isEnglish ? NoContextEn : NoContextVi;

        var answer = isEnglish
            ? $"Published games on GameVault similar to {currentTitle}: {string.Join("; ", descriptions)}."
            : $"Các game đang phát hành trên GameVault có cùng thể loại với {currentTitle}: {string.Join("; ", descriptions)}.";

        return BuildValidatedResponse(answer, sources, isEnglish);
    }

    private static string FormatDirectInfoAnswer(string title, PublicGame game, decimal finalPrice, bool isEnglish)
    {
        var categoryPart = game.Categories.Length > 0
            ? (isEnglish
                ? $"Categories: {string.Join(", ", game.Categories)}. "
                : $"Thể loại: {string.Join(", ", game.Categories)}. ")
            : string.Empty;

        var redactedDesc = AiText.Redact(game.Description ?? string.Empty).Trim();
        var descSnippet = redactedDesc.Length > MaxDirectDescriptionChars
            ? redactedDesc[..MaxDirectDescriptionChars].TrimEnd() + "..."
            : redactedDesc;
        var descPart = descSnippet.Length > 0 && !RagChatService.IsUnsafeOutput(descSnippet)
            ? (isEnglish ? $"Description: {descSnippet} " : $"Mô tả: {descSnippet} ")
            : string.Empty;

        var pricePart = FormatPriceAnswer(title, game, finalPrice, isEnglish);
        return $"{categoryPart}{descPart}{pricePart}".Trim();
    }

    private static string FormatComparisonSummary(string title, PublicGame game, decimal finalPrice, bool isEnglish)
    {
        var cats = game.Categories.Length > 0
            ? (isEnglish ? $"categories {string.Join(", ", game.Categories)}, " : $"thể loại {string.Join(", ", game.Categories)}, ")
            : string.Empty;

        if (game.DiscountPercent > 0 && game.Price > 0)
        {
            return isEnglish
                ? $"{title} ({cats}list price {FormatMoney(game.Price, game.Currency, isEnglish)}, {game.DiscountPercent}% off, final price {(finalPrice == 0 ? "Free" : FormatMoney(finalPrice, game.Currency, isEnglish))})"
                : $"{title} ({cats}giá gốc {FormatMoney(game.Price, game.Currency, isEnglish)}, giảm {game.DiscountPercent}%, giá hiện tại {(finalPrice == 0 ? "Miễn phí" : FormatMoney(finalPrice, game.Currency, isEnglish))})";
        }

        if (finalPrice == 0)
        {
            return isEnglish
                ? $"{title} ({cats}Free)"
                : $"{title} ({cats}Miễn phí)";
        }

        return isEnglish
            ? $"{title} ({cats}list price {FormatMoney(game.Price, game.Currency, isEnglish)}, 0% discount, final price {FormatMoney(finalPrice, game.Currency, isEnglish)})"
            : $"{title} ({cats}giá gốc {FormatMoney(game.Price, game.Currency, isEnglish)}, giảm 0%, giá hiện tại {FormatMoney(finalPrice, game.Currency, isEnglish)})";
    }

    private static string FormatPriceComparison(
        string titleA, decimal priceA, string currencyA,
        string titleB, decimal priceB, string currencyB,
        bool isEnglish)
    {
        if (!string.Equals(currencyA, currencyB, StringComparison.OrdinalIgnoreCase))
        {
            return isEnglish
                ? "The two games use different currencies, so an exact price difference is not calculated."
                : "Hai game sử dụng đơn vị tiền tệ khác nhau nên không tính chênh lệch trực tiếp.";
        }

        if (priceA == priceB)
        {
            var samePrice = priceA == 0
                ? (isEnglish ? "Free" : "Miễn phí")
                : FormatMoney(priceA, currencyA, isEnglish);
            return isEnglish
                ? $"Both games currently have the same final price ({samePrice})."
                : $"Cả hai game hiện có cùng mức giá cuối cùng ({samePrice}).";
        }

        var diff = Math.Abs(priceA - priceB);
        var cheaper = priceA < priceB ? titleA : titleB;
        var pricier = priceA < priceB ? titleB : titleA;

        return isEnglish
            ? $"{cheaper} has a lower current price than {pricier} by {FormatMoney(diff, currencyA, isEnglish)}."
            : $"{cheaper} có giá hiện tại thấp hơn {pricier} là {FormatMoney(diff, currencyA, isEnglish)}.";
    }

    private static string FormatPriceAnswer(string title, PublicGame game, decimal finalPrice, bool isEnglish)
    {
        if (game.DiscountPercent > 0 && game.Price > 0)
        {
            if (finalPrice == 0)
            {
                return isEnglish
                    ? $"{title} has a list price of {FormatMoney(game.Price, game.Currency, isEnglish)} with a {game.DiscountPercent}% discount, so its current price is Free ({FormatMoney(0m, game.Currency, isEnglish)})."
                    : $"{title} có giá niêm yết {FormatMoney(game.Price, game.Currency, isEnglish)}, đang giảm {game.DiscountPercent}%, nên giá hiện tại là Miễn phí ({FormatMoney(0m, game.Currency, isEnglish)}).";
            }

            return isEnglish
                ? $"{title} has a list price of {FormatMoney(game.Price, game.Currency, isEnglish)}, a {game.DiscountPercent}% discount, and a current price of {FormatMoney(finalPrice, game.Currency, isEnglish)}."
                : $"{title} có giá niêm yết {FormatMoney(game.Price, game.Currency, isEnglish)}, mức giảm {game.DiscountPercent}% và giá hiện tại là {FormatMoney(finalPrice, game.Currency, isEnglish)}.";
        }

        if (finalPrice == 0)
        {
            return isEnglish
                ? $"{title} is currently Free ({FormatMoney(0m, game.Currency, isEnglish)}, 0% discount)."
                : $"{title} hiện đang Miễn phí ({FormatMoney(0m, game.Currency, isEnglish)}, giảm 0%).";
        }

        return isEnglish
            ? $"{title} currently has a list price of {FormatMoney(game.Price, game.Currency, isEnglish)} with 0% discount (current price: {FormatMoney(finalPrice, game.Currency, isEnglish)})."
            : $"{title} hiện có giá niêm yết {FormatMoney(game.Price, game.Currency, isEnglish)}, giảm 0% (giá hiện tại: {FormatMoney(finalPrice, game.Currency, isEnglish)}).";
    }

    private static string FormatIsFreeAnswer(string title, PublicGame game, decimal finalPrice, bool isEnglish)
    {
        if (finalPrice == 0)
        {
            if (game.DiscountPercent == 100 && game.Price > 0)
            {
                return isEnglish
                    ? $"Yes, {title} is currently free because it has a 100% discount off its {FormatMoney(game.Price, game.Currency, isEnglish)} list price. You can sign in and claim it from its game detail page."
                    : $"Có, {title} hiện đang miễn phí nhờ mức giảm 100% từ giá niêm yết {FormatMoney(game.Price, game.Currency, isEnglish)}. Bạn có thể đăng nhập và chọn Claim game tại trang chi tiết game.";
            }

            return isEnglish
                ? $"Yes, {title} is free ({FormatMoney(0m, game.Currency, isEnglish)}). You can sign in and claim it on its game detail page."
                : $"Có, {title} là game miễn phí ({FormatMoney(0m, game.Currency, isEnglish)}). Bạn có thể đăng nhập và chọn Claim game tại trang chi tiết game.";
        }

        var discountNote = game.DiscountPercent > 0
            ? (isEnglish
                ? $" ({game.DiscountPercent}% off from {FormatMoney(game.Price, game.Currency, isEnglish)})"
                : $" (đã giảm {game.DiscountPercent}% từ {FormatMoney(game.Price, game.Currency, isEnglish)})")
            : string.Empty;

        return isEnglish
            ? $"No, {title} is not free. Its current price is {FormatMoney(finalPrice, game.Currency, isEnglish)}{discountNote}."
            : $"Không, {title} không miễn phí. Giá hiện tại của game là {FormatMoney(finalPrice, game.Currency, isEnglish)}{discountNote}.";
    }

    private static string FormatCategoriesAnswer(string title, PublicGame game, bool isEnglish)
    {
        if (game.Categories.Length == 0)
        {
            return isEnglish
                ? $"{title} does not currently have any active categories listed on GameVault."
                : $"{title} hiện chưa có thể loại đang hoạt động nào được hiển thị trên GameVault.";
        }

        var categories = string.Join(", ", game.Categories);
        return isEnglish
            ? $"{title} belongs to the following active categories on GameVault: {categories}."
            : $"{title} thuộc thể loại: {categories}.";
    }

    private static string FormatAvailabilityAnswer(string title, PublicGame game, decimal finalPrice, bool isEnglish)
    {
        var priceNote = finalPrice == 0
            ? (isEnglish ? "and is currently free to claim" : "và hiện đang miễn phí để nhận")
            : (isEnglish
                ? $"with a current price of {FormatMoney(finalPrice, game.Currency, isEnglish)}"
                : $"với giá hiện tại là {FormatMoney(finalPrice, game.Currency, isEnglish)}");

        return isEnglish
            ? $"Yes, {title} is currently published and available on the GameVault Store {priceNote}."
            : $"Có, {title} hiện đang được phát hành trên GameVault Store {priceNote}.";
    }

    private static string FormatHowToBuyAnswer(string title, PublicGame game, decimal finalPrice, bool isEnglish)
    {
        if (finalPrice == 0)
        {
            return isEnglish
                ? $"{title} is currently free ({FormatMoney(0m, game.Currency, isEnglish)}). Sign in to GameVault, open the {title} detail page, and select Claim game if available to add it to My Library."
                : $"{title} hiện đang miễn phí ({FormatMoney(0m, game.Currency, isEnglish)}). Bạn chỉ cần đăng nhập GameVault, mở trang chi tiết của {title} và chọn Claim game để thêm vào Thư viện.";
        }

        return isEnglish
            ? $"{title} is currently priced at {FormatMoney(finalPrice, game.Currency, isEnglish)}. Sign in to GameVault, open the {title} detail page, create an order, and pay on Checkout using VNPay, Wallet, or Mock Payment to receive the game in My Library."
            : $"{title} hiện có giá {FormatMoney(finalPrice, game.Currency, isEnglish)}. Để mua, bạn đăng nhập GameVault, mở trang chi tiết của {title}, tạo đơn hàng và thanh toán tại màn hình Checkout bằng VNPay, Ví của tôi hoặc Thanh toán mô phỏng. Sau khi hoàn tất, game sẽ xuất hiện ngay trong Thư viện.";
    }

    private static ChatResponse BuildValidatedResponse(string answer, IReadOnlyList<ChatSource> sources, bool isEnglish)
    {
        var trimmed = answer.Trim();
        if (trimmed.Length is 0 or > 1800 || RagChatService.IsUnsafeOutput(trimmed))
            return isEnglish ? NoContextEn : NoContextVi;

        foreach (var source in sources)
        {
            if (!IsValidGameSource(source))
                return isEnglish ? NoContextEn : NoContextVi;
        }

        return new(trimmed, sources);
    }

    private static ChatSource? BuildVerifiedGameSource(PublicGame game)
    {
        if (game.Id == Guid.Empty)
            return null;

        var redacted = AiText.Redact(game.Title).Trim();
        if (redacted.Length == 0)
            return null;

        if (redacted.Length > 200)
            redacted = redacted[..(char.IsHighSurrogate(redacted[199]) ? 199 : 200)];

        var source = new ChatSource(redacted, $"/store/games/{game.Id:D}", KnowledgeCatalog.Game);
        return IsValidGameSource(source) ? source : null;
    }

    private static bool IsValidGameSource(ChatSource source) =>
        source.SourceType == KnowledgeCatalog.Game &&
        !string.IsNullOrWhiteSpace(source.Title) &&
        source.Title.Length <= 200 &&
        ValidGameUrl().IsMatch(source.Url);

    public static string FormatMoney(decimal amount, string currency, bool isEnglish = false)
    {
        var format = amount % 1m == 0m ? "#,##0" : "#,##0.##";
        if (string.Equals(currency, "VND", StringComparison.OrdinalIgnoreCase))
        {
            return isEnglish
                ? $"{amount.ToString(format, CultureInfo.InvariantCulture)} VND"
                : $"{amount.ToString(format, ViCulture)} ₫";
        }

        return $"{amount.ToString(format, isEnglish ? CultureInfo.InvariantCulture : ViCulture)} {currency}";
    }

    [GeneratedRegex(@"^/store/games/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidGameUrl();
}
