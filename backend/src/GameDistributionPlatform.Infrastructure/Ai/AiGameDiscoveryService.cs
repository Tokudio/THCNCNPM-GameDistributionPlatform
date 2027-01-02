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
    ILogger<AiGameDiscoveryService>? logger = null,
    AiOptions? options = null) : IAiGameDiscoveryService
{
    internal AiContextResolver ContextResolver => resolver;

    private const int MaxSimilarGames = 4;
    private const int MaxListedGames = 12;
    private const int MaxCatalogOverviewSamples = 6;
    private const int MaxAmbiguousSuggestions = 4;
    private const int MaxDirectDescriptionChars = 260;
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly ChatSource StoreCatalogGuideSourceVi = new("Danh mục Store", "/store/games", KnowledgeCatalog.Guide);
    private static readonly ChatSource StoreCatalogGuideSourceEn = new("Store Catalog", "/store/games", KnowledgeCatalog.Guide);
    private static ChatSource StoreCatalogGuideSource(bool isEnglish) => isEnglish ? StoreCatalogGuideSourceEn : StoreCatalogGuideSourceVi;

    private static readonly (string Alias, string[] CanonicalKeywords)[] CategoryAliases =
    [
        ("nhap vai", ["rpg", "role-playing", "role playing", "nhap vai"]),
        ("hanh dong", ["action", "hanh dong"]),
        ("chien thuat", ["strategy", "tactics", "tactical", "chien thuat"]),
        ("phieu luu", ["adventure", "phieu luu"]),
        ("mo phong", ["simulation", "sim", "mo phong"]),
        ("giai do", ["puzzle", "giai do"]),
        ("dua xe", ["racing", "dua xe"]),
        ("kinh di", ["horror", "kinh di"]),
        ("ban sung", ["shooter", "fps", "tps", "ban sung"]),
        ("the thao", ["sports", "sport", "the thao"]),
        ("sinh ton", ["survival", "sinh ton"]),
        ("indie", ["indie"]),
        ("rpg", ["rpg", "nhap vai", "role-playing"]),
        ("action", ["action", "hanh dong"]),
        ("strategy", ["strategy", "tactics", "chien thuat"]),
        ("adventure", ["adventure", "phieu luu"]),
        ("simulation", ["simulation", "mo phong"]),
        ("puzzle", ["puzzle", "giai do"]),
        ("racing", ["racing", "dua xe"]),
        ("horror", ["horror", "kinh di"]),
        ("shooter", ["shooter", "fps", "ban sung"]),
        ("sports", ["sports", "the thao"]),
        ("survival", ["survival", "sinh ton"]),
    ];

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

            ContextualFollowUpKind.Requirements => BuildValidatedResponse(
                FormatRequirementsAnswer(title, game, isEnglish), [verifiedSource], isEnglish),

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
            StandaloneDiscoveryKind.DiscountedOrFreeGames => await AnswerDiscountedOrFreeGamesAsync(isEnglish, cancellationToken),
            StandaloneDiscoveryKind.CheapestGames => await AnswerPriceRankedGamesAsync(mostExpensive: false, isEnglish, cancellationToken),
            StandaloneDiscoveryKind.MostExpensiveGames => await AnswerPriceRankedGamesAsync(mostExpensive: true, isEnglish, cancellationToken),
            StandaloneDiscoveryKind.CatalogCount => await AnswerCatalogCountAsync(question, isEnglish, cancellationToken),
            StandaloneDiscoveryKind.PublishedCatalogList => await AnswerPublishedCatalogAsync(isEnglish, cancellationToken),
            StandaloneDiscoveryKind.DirectGamePrice or
            StandaloneDiscoveryKind.DirectGameIsFree or
            StandaloneDiscoveryKind.DirectGameAvailability or
            StandaloneDiscoveryKind.DirectGameInfo or
            StandaloneDiscoveryKind.DirectGameRequirements => await AnswerDirectGameLookupAsync(kind, question, isEnglish, cancellationToken),
            StandaloneDiscoveryKind.CompareTwoGames => await AnswerCompareTwoGamesAsync(question, recentHistory, isEnglish, cancellationToken),
            _ => null
        };
    }

    private async Task<ChatResponse> AnswerFreeGamesAsync(bool isEnglish, CancellationToken cancellationToken)
    {
        var published = await LoadPublishedBoundedAsync(cancellationToken);
        var priced = published
            .Select(game => (Game: game, FinalPrice: OrderPricing.Total(game.Price, game.DiscountPercent)))
            .ToArray();
        var freeGames = priced
            .Where(item => item.FinalPrice == 0)
            .OrderBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Game.Id)
            .ToArray();

        if (freeGames.Length == 0)
        {
            var lowestPaid = priced
                .Where(item => item.FinalPrice > 0)
                .OrderBy(item => item.FinalPrice)
                .ThenBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Game.Id)
                .Take(3)
                .ToArray();

            var emptySources = new List<ChatSource>(lowestPaid.Length + 1);
            var suggestions = new List<string>(lowestPaid.Length);

            foreach (var (game, finalPrice) in lowestPaid)
            {
                var source = BuildVerifiedGameSource(game);
                if (source is null) continue;
                suggestions.Add($"{source.Title} ({FormatPriceBadge(game, finalPrice, isEnglish)})");
                emptySources.Add(source);
            }

            emptySources.Add(StoreCatalogGuideSource(isEnglish));

            var emptyAnswer = suggestions.Count > 0
                ? (isEnglish
                    ? $"GameVault currently has no free (0 VND) published games. You can check out the lowest-priced titles currently available on the Store: {string.Join("; ", suggestions)}, or browse the full Store catalog."
                    : $"Hiện tại GameVault chưa có trò chơi miễn phí (0 ₫) nào đang phát hành. Bạn có thể tham khảo ngay các trò chơi có giá thấp nhất trên Cửa hàng: {string.Join("; ", suggestions)}, hoặc xem toàn bộ danh mục Cửa hàng.")
                : (isEnglish
                    ? "GameVault currently has no free (0 VND) published games. You can check back anytime in the Store catalog."
                    : "Hiện tại GameVault chưa có trò chơi miễn phí (0 ₫) nào đang phát hành. Bạn có thể xem thêm các trò chơi mới tại danh mục Cửa hàng.");

            return BuildValidatedResponse(emptyAnswer, emptySources, isEnglish);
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
                    ? $"Free — 0 VND, 100% off from {FormatMoney(game.Price, game.Currency, isEnglish)}"
                    : $"Miễn phí (0 ₫), giảm 100% từ {FormatMoney(game.Price, game.Currency, isEnglish)}")
                : (isEnglish ? "Free (0 VND)" : "Miễn phí (0 ₫)");
            var catPart = game.Categories.Length > 0 ? $", {FormatCategoriesForLanguage(game.Categories, isEnglish)}" : string.Empty;
            descriptions.Add($"{source.Title} ({note}{catPart})");
            sources.Add(source);
        }

        if (sources.Count == 0)
            return isEnglish ? NoContextEn : NoContextVi;

        var moreNote = freeGames.Length > shown.Length
            ? (isEnglish
                ? $" Showing the first {shown.Length} of {freeGames.Length} free games."
                : $" Đang hiển thị {shown.Length} trong tổng số {freeGames.Length} trò chơi miễn phí.")
            : string.Empty;

        var answer = isEnglish
            ? $"Currently free published games on GameVault ({freeGames.Length}): {string.Join("; ", descriptions)}.{moreNote} Open a game's detail page and click \"Claim free\" to add it directly to My Library."
            : $"Các trò chơi đang phát hành miễn phí trên GameVault ({freeGames.Length} game): {string.Join("; ", descriptions)}.{moreNote} Bạn có thể mở trang chi tiết trò chơi và bấm \"Nhận miễn phí\" để thêm ngay vào Thư viện.";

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
                ? "There are currently no discounted or promotional published games on the GameVault Store. You can browse all available titles in the Store catalog."
                : "Hiện tại chưa có trò chơi nào đang khuyến mãi hoặc giảm giá trên GameVault Store. Bạn có thể xem toàn bộ danh mục Cửa hàng để khám phá các trò chơi hiện có.";
            return BuildValidatedResponse(empty, [StoreCatalogGuideSource(isEnglish)], isEnglish);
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

    private async Task<ChatResponse> AnswerDiscountedOrFreeGamesAsync(bool isEnglish, CancellationToken cancellationToken)
    {
        var published = await LoadPublishedBoundedAsync(cancellationToken);
        var priced = published
            .Select(game => (Game: game, FinalPrice: OrderPricing.Total(game.Price, game.DiscountPercent)))
            .ToArray();

        var discounted = priced
            .Where(item => item.Game.DiscountPercent > 0 && item.Game.Price > 0)
            .OrderByDescending(item => item.Game.DiscountPercent)
            .ThenBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Game.Id)
            .ToArray();

        var freeGames = priced
            .Where(item => item.FinalPrice == 0)
            .OrderBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Game.Id)
            .ToArray();

        if (discounted.Length == 0 && freeGames.Length == 0)
        {
            var lowestPaid = priced
                .Where(item => item.FinalPrice > 0)
                .OrderBy(item => item.FinalPrice)
                .ThenBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Game.Id)
                .Take(3)
                .ToArray();

            var emptySources = new List<ChatSource>(lowestPaid.Length + 1);
            var suggestions = new List<string>(lowestPaid.Length);
            foreach (var (game, finalPrice) in lowestPaid)
            {
                var src = BuildVerifiedGameSource(game);
                if (src is null) continue;
                suggestions.Add($"{src.Title} ({FormatPriceBadge(game, finalPrice, isEnglish)})");
                emptySources.Add(src);
            }
            emptySources.Add(StoreCatalogGuideSource(isEnglish));

            var emptyAnswer = suggestions.Count > 0
                ? (isEnglish
                    ? $"GameVault currently has no discounted or free (0 VND) published games. The lowest-priced titles currently available are: {string.Join("; ", suggestions)}."
                    : $"Hiện tại GameVault chưa có trò chơi nào đang giảm giá hoặc miễn phí (0 ₫). Bạn có thể tham khảo các trò chơi có giá thấp nhất hiện tại: {string.Join("; ", suggestions)}.")
                : (isEnglish
                    ? "GameVault currently has no discounted or free (0 VND) published games. You can browse the Store catalog for available titles."
                    : "Hiện tại GameVault chưa có trò chơi nào đang giảm giá hoặc miễn phí (0 ₫). Bạn có thể xem thêm tại danh mục Cửa hàng.");
            return BuildValidatedResponse(emptyAnswer, emptySources, isEnglish);
        }

        const int maxPerGroup = 6;
        var sources = new List<ChatSource>(MaxListedGames);
        void AddSourceUnique(ChatSource src)
        {
            if (sources.Count < MaxListedGames && sources.All(s => s.Url != src.Url))
                sources.Add(src);
        }

        var sections = new List<string>(2);

        if (discounted.Length > 0)
        {
            var discountItems = new List<string>();
            foreach (var (game, finalPrice) in discounted.Take(maxPerGroup))
            {
                var src = BuildVerifiedGameSource(game);
                if (src is null) continue;
                var detail = isEnglish
                    ? $"list price {FormatMoney(game.Price, game.Currency, true)}, {game.DiscountPercent}% off, now {(finalPrice == 0 ? "Free (0 VND)" : FormatMoney(finalPrice, game.Currency, true))}"
                    : $"giá gốc {FormatMoney(game.Price, game.Currency, false)}, giảm {game.DiscountPercent}%, còn {(finalPrice == 0 ? "Miễn phí (0 ₫)" : FormatMoney(finalPrice, game.Currency, false))}";
                discountItems.Add($"{src.Title} ({detail})");
                AddSourceUnique(src);
            }

            if (discountItems.Count > 0)
            {
                sections.Add(isEnglish
                    ? $"Discounted games ({discounted.Length}): {string.Join("; ", discountItems)}."
                    : $"Game đang giảm giá ({discounted.Length} game): {string.Join("; ", discountItems)}.");
            }
        }
        else
        {
            sections.Add(isEnglish
                ? "Discounted games: none are currently on sale."
                : "Game đang giảm giá: hiện chưa có trò chơi nào đang khuyến mãi.");
        }

        if (freeGames.Length > 0)
        {
            var freeItems = new List<string>();
            foreach (var (game, _) in freeGames.Take(maxPerGroup))
            {
                var src = BuildVerifiedGameSource(game);
                if (src is null) continue;
                var catPart = game.Categories.Length > 0
                    ? $", {FormatCategoriesForLanguage(game.Categories, isEnglish)}"
                    : string.Empty;
                var freeTag = game.DiscountPercent == 100 && game.Price > 0
                    ? (isEnglish
                        ? $"Free — 0 VND, 100% off from {FormatMoney(game.Price, game.Currency, true)}"
                        : $"Miễn phí (0 ₫), giảm 100% từ {FormatMoney(game.Price, game.Currency, false)}")
                    : (isEnglish ? "Free — 0 VND" : "Miễn phí (0 ₫)");
                freeItems.Add($"{src.Title} ({freeTag}{catPart})");
                AddSourceUnique(src);
            }

            if (freeItems.Count > 0)
            {
                sections.Add(isEnglish
                    ? $"Free games ({freeGames.Length}): {string.Join("; ", freeItems)}."
                    : $"Game miễn phí ({freeGames.Length} game): {string.Join("; ", freeItems)}.");
            }
        }
        else
        {
            sections.Add(isEnglish
                ? "Free games: none are currently free (0 VND)."
                : "Game miễn phí: hiện chưa có trò chơi miễn phí (0 ₫).");
        }

        if (sources.Count == 0)
            return isEnglish ? NoContextEn : NoContextVi;

        var combinedAnswer = string.Join(" ", sections);
        return BuildValidatedResponse(combinedAnswer, sources, isEnglish);
    }

    private async Task<ChatResponse> AnswerPriceRankedGamesAsync(bool mostExpensive, bool isEnglish, CancellationToken cancellationToken)
    {
        var published = await LoadPublishedBoundedAsync(cancellationToken);
        if (published.Count == 0)
        {
            var empty = isEnglish
                ? "There are currently no published games available on the GameVault Store."
                : "Hiện tại chưa có game nào đang phát hành trên GameVault Store.";
            return BuildValidatedResponse(empty, [], isEnglish);
        }

        const int maxRanked = 5;
        var withFinalPrice = published
            .Select(game => (Game: game, FinalPrice: OrderPricing.Total(game.Price, game.DiscountPercent)))
            .ToArray();

        if (!mostExpensive)
        {
            var freeList = withFinalPrice
                .Where(item => item.FinalPrice == 0)
                .OrderBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Game.Id)
                .ToArray();
            var paidList = withFinalPrice
                .Where(item => item.FinalPrice > 0)
                .OrderBy(item => item.FinalPrice)
                .ThenBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Game.Id)
                .ToArray();

            var sources = new List<ChatSource>(maxRanked + 2);
            void AppendSource(PublicGame g)
            {
                var src = BuildVerifiedGameSource(g);
                if (src is not null && sources.All(s => s.Url != src.Url) && sources.Count < 7)
                    sources.Add(src);
            }

            if (freeList.Length > 0 && paidList.Length > 0)
            {
                var shownFree = freeList.Take(3).ToArray();
                var shownPaid = paidList.Take(3).ToArray();
                var freeNames = new List<string>(shownFree.Length);
                foreach (var (g, _) in shownFree)
                {
                    var src = BuildVerifiedGameSource(g);
                    if (src is null) continue;
                    freeNames.Add($"{src.Title} ({(isEnglish ? "Free — 0 VND" : "Miễn phí — 0 ₫")})");
                    AppendSource(g);
                }

                var paidNames = new List<string>(shownPaid.Length);
                foreach (var (g, fp) in shownPaid)
                {
                    var src = BuildVerifiedGameSource(g);
                    if (src is null) continue;
                    paidNames.Add($"{src.Title} ({FormatPriceBadge(g, fp, isEnglish)})");
                    AppendSource(g);
                }

                if (sources.Count == 0)
                    return isEnglish ? NoContextEn : NoContextVi;

                var answer = isEnglish
                    ? $"GameVault currently has {freeList.Length} free game(s) (0 VND): {string.Join("; ", freeNames)}. Among paid games, the lowest-priced right now are: {string.Join("; ", paidNames)}."
                    : $"GameVault hiện có {freeList.Length} trò chơi Miễn phí (0 ₫): {string.Join("; ", freeNames)}. Nếu tính riêng trò chơi trả phí, rẻ nhất hiện tại là: {string.Join("; ", paidNames)}.";
                return BuildValidatedResponse(answer, sources, isEnglish);
            }

            if (freeList.Length > 0)
            {
                var shownFree = freeList.Take(maxRanked).ToArray();
                var freeNames = new List<string>(shownFree.Length);
                foreach (var (g, _) in shownFree)
                {
                    var src = BuildVerifiedGameSource(g);
                    if (src is null) continue;
                    freeNames.Add($"{src.Title} ({(isEnglish ? "Free — 0 VND" : "Miễn phí — 0 ₫")})");
                    AppendSource(g);
                }

                if (sources.Count == 0)
                    return isEnglish ? NoContextEn : NoContextVi;

                var answer = isEnglish
                    ? $"All lowest-priced published games on GameVault are currently Free (0 VND): {string.Join("; ", freeNames)}."
                    : $"Các trò chơi rẻ nhất trên GameVault hiện đều đang Miễn phí (0 ₫): {string.Join("; ", freeNames)}.";
                return BuildValidatedResponse(answer, sources, isEnglish);
            }

            var shownCheapestPaid = paidList.Take(maxRanked).ToArray();
            var cheapestPaidDesc = new List<string>(shownCheapestPaid.Length);
            foreach (var (g, fp) in shownCheapestPaid)
            {
                var src = BuildVerifiedGameSource(g);
                if (src is null) continue;
                cheapestPaidDesc.Add($"{src.Title} ({FormatPriceBadge(g, fp, isEnglish)})");
                AppendSource(g);
            }

            if (sources.Count == 0)
                return isEnglish ? NoContextEn : NoContextVi;

            var cheapestPaidAnswer = isEnglish
                ? $"Lowest-priced published games on GameVault (by current final price): {string.Join("; ", cheapestPaidDesc)}."
                : $"Các trò chơi có giá thấp nhất hiện tại trên GameVault (tính theo giá sau giảm): {string.Join("; ", cheapestPaidDesc)}.";
            return BuildValidatedResponse(cheapestPaidAnswer, sources, isEnglish);
        }

        var mostExpensiveList = withFinalPrice
            .OrderByDescending(item => item.FinalPrice)
            .ThenBy(item => item.Game.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Game.Id)
            .Take(maxRanked)
            .ToArray();

        var expensiveDescriptions = new List<string>(mostExpensiveList.Length);
        var expensiveSources = new List<ChatSource>(mostExpensiveList.Length);

        foreach (var (game, finalPrice) in mostExpensiveList)
        {
            var source = BuildVerifiedGameSource(game);
            if (source is null) continue;

            expensiveDescriptions.Add($"{source.Title} ({FormatPriceBadge(game, finalPrice, isEnglish)})");
            expensiveSources.Add(source);
        }

        if (expensiveSources.Count == 0)
            return isEnglish ? NoContextEn : NoContextVi;

        var expensiveAnswer = isEnglish
            ? $"Highest-priced published games on GameVault right now (by current final price): {string.Join("; ", expensiveDescriptions)}."
            : $"Các trò chơi có giá cao nhất hiện tại trên GameVault (tính theo giá sau giảm): {string.Join("; ", expensiveDescriptions)}.";

        return BuildValidatedResponse(expensiveAnswer, expensiveSources, isEnglish);
    }

    private async Task<ChatResponse> AnswerCatalogCountAsync(string question, bool isEnglish, CancellationToken cancellationToken)
    {
        var catalog = new KnowledgeCatalog(db);
        var totalPublished = await catalog.Published().CountAsync(cancellationToken);

        // Kiểm tra xem người dùng có đang hỏi đếm theo thể loại cụ thể hay không
        var categoryFilter = await TryMatchRequestedCategoriesAsync(question, cancellationToken);
        if (categoryFilter is { } requested)
        {
            var matchedIds = requested.CategoryIds;
            var matchedGames = await KnowledgeCatalog
                .Project(catalog.Published()
                    .Where(game => game.GameCategories.Any(link => matchedIds.Contains(link.CategoryId) && link.Category.IsActive))
                    .OrderBy(game => game.Title)
                    .ThenBy(game => game.Id))
                .ToListAsync(cancellationToken);

            var requestedCategoryName = isEnglish
                ? BilingualGenreTaxonomy.FormatEnglishCategoryList([requested.DisplayName], 1)
                : requested.DisplayName;

            if (matchedGames.Count == 0)
            {
                var noneInCat = isEnglish
                    ? $"There are currently 0 published games in the {requestedCategoryName} category on GameVault (out of {totalPublished} published games total on the Store)."
                    : $"Hiện tại chưa có trò chơi nào đang phát hành thuộc thể loại {requestedCategoryName} trên GameVault (tổng cộng Cửa hàng đang có {totalPublished} trò chơi phát hành).";
                return BuildValidatedResponse(noneInCat, [StoreCatalogGuideSource(isEnglish)], isEnglish);
            }

            var sample = matchedGames.Take(MaxCatalogOverviewSamples).ToArray();
            var sampleDesc = new List<string>(sample.Length);
            var sources = new List<ChatSource>(sample.Length + 1);
            foreach (var g in sample)
            {
                var src = BuildVerifiedGameSource(g);
                if (src is null) continue;
                var fp = OrderPricing.Total(g.Price, g.DiscountPercent);
                sampleDesc.Add($"{src.Title} ({FormatPriceBadge(g, fp, isEnglish)})");
                sources.Add(src);
            }
            sources.Add(StoreCatalogGuideSource(isEnglish));

            var moreNote = matchedGames.Count > sample.Length
                ? (isEnglish
                    ? $" Showing {sample.Length} representative titles."
                    : $" Tiêu biểu gồm {sample.Length} trò chơi trên.")
                : string.Empty;

            var catAnswer = isEnglish
                ? $"GameVault currently has {matchedGames.Count} published game(s) in the {requestedCategoryName} category: {string.Join("; ", sampleDesc)}.{moreNote}"
                : $"Hiện tại GameVault có {matchedGames.Count} trò chơi đang phát hành thuộc thể loại {requestedCategoryName}: {string.Join("; ", sampleDesc)}.{moreNote}";
            return BuildValidatedResponse(catAnswer, sources, isEnglish);
        }

        if (totalPublished == 0)
        {
            var empty = isEnglish
                ? "There are currently 0 published games available on the GameVault Store."
                : "Hiện tại GameVault Store chưa có trò chơi nào đang được phát hành (0 trò chơi).";
            return BuildValidatedResponse(empty, [StoreCatalogGuideSource(isEnglish)], isEnglish);
        }

        // Đếm chính xác miễn phí vs trả phí từ toàn bộ game Published trong SQL
        var priceRows = await catalog.Published()
            .Select(game => new { game.Price, game.DiscountPercent })
            .ToListAsync(cancellationToken);
        var freeCount = priceRows.Count(row => OrderPricing.Total(row.Price, row.DiscountPercent) == 0);
        var paidCount = totalPublished - freeCount;

        var featured = await KnowledgeCatalog
            .Project(catalog.Published().OrderBy(game => game.Title).ThenBy(game => game.Id).Take(MaxCatalogOverviewSamples))
            .ToListAsync(cancellationToken);

        var descriptions = new List<string>(featured.Count);
        var overviewSources = new List<ChatSource>(featured.Count + 1);
        foreach (var game in featured)
        {
            var src = BuildVerifiedGameSource(game);
            if (src is null) continue;
            var fp = OrderPricing.Total(game.Price, game.DiscountPercent);
            descriptions.Add($"{src.Title} ({FormatPriceBadge(game, fp, isEnglish)})");
            overviewSources.Add(src);
        }
        overviewSources.Add(StoreCatalogGuideSource(isEnglish));

        var sampleText = descriptions.Count > 0
            ? (isEnglish
                ? $" Featured titles include: {string.Join("; ", descriptions)}."
                : $" Một số tựa game tiêu biểu: {string.Join("; ", descriptions)}.")
            : string.Empty;

        var totalAnswer = isEnglish
            ? $"GameVault currently has {totalPublished} published game(s) in total ({freeCount} free, {paidCount} paid).{sampleText} You can browse the full catalog in the Store."
            : $"Hiện tại GameVault đang phát hành tổng cộng {totalPublished} trò chơi (gồm {freeCount} trò chơi miễn phí và {paidCount} trò chơi trả phí).{sampleText} Bạn có thể xem toàn bộ danh sách trong Cửa hàng.";

        return BuildValidatedResponse(totalAnswer, overviewSources, isEnglish);
    }

    private async Task<(IReadOnlyList<Guid> CategoryIds, string DisplayName)?> TryMatchRequestedCategoriesAsync(
        string question,
        CancellationToken cancellationToken)
    {
        var foldedQuestion = AiIntentClassifier.FoldVietnamese(question);
        var activeCategories = await db.Categories.AsNoTracking()
            .Where(cat => cat.IsActive)
            .Select(cat => new { cat.Id, cat.Name })
            .ToListAsync(cancellationToken);

        if (activeCategories.Count == 0)
            return null;

        var matched = new List<(Guid Id, string Name)>();

        // 1. Direct active category name match in question (folded)
        foreach (var cat in activeCategories.OrderByDescending(c => c.Name.Length))
        {
            var foldedName = AiIntentClassifier.FoldVietnamese(cat.Name);
            if (foldedName.Length >= 2 && AiContextResolver.ContainsWholePhrase(foldedQuestion, foldedName))
                matched.Add((cat.Id, cat.Name));
        }

        // 2. Vietnamese <-> English common genre alias matching against active DB categories
        foreach (var (alias, canonicalKeywords) in CategoryAliases)
        {
            if (!AiContextResolver.ContainsWholePhrase(foldedQuestion, alias))
                continue;

            foreach (var cat in activeCategories)
            {
                if (matched.Any(item => item.Id == cat.Id))
                    continue;

                var foldedName = AiIntentClassifier.FoldVietnamese(cat.Name);
                if (canonicalKeywords.Any(kw => AiContextResolver.ContainsWholePhrase(foldedName, kw) || foldedName.Contains(kw, StringComparison.Ordinal)))
                    matched.Add((cat.Id, cat.Name));
            }
        }

        if (matched.Count == 0)
            return null;

        return (matched.Select(item => item.Id).Distinct().ToArray(), matched[0].Name);
    }

    private static string FormatPriceBadge(PublicGame game, decimal finalPrice, bool isEnglish)
    {
        if (finalPrice == 0)
            return isEnglish ? "Free — 0 VND" : "Miễn phí — 0 ₫";

        if (game.DiscountPercent > 0 && game.Price > 0)
        {
            return isEnglish
                ? $"{FormatMoney(finalPrice, game.Currency, true)}, {game.DiscountPercent}% off from {FormatMoney(game.Price, game.Currency, true)}"
                : $"{FormatMoney(finalPrice, game.Currency, false)}, giảm {game.DiscountPercent}% từ {FormatMoney(game.Price, game.Currency, false)}";
        }

        return FormatMoney(finalPrice, game.Currency, isEnglish);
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
            var catPart = game.Categories.Length > 0
                ? $"{(isEnglish ? BilingualGenreTaxonomy.FormatEnglishCategoryList(game.Categories) : string.Join(", ", game.Categories))}, "
                : string.Empty;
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

    private async Task<ChatResponse?> AnswerDirectGameLookupAsync(
        StandaloneDiscoveryKind kind,
        string question,
        bool isEnglish,
        CancellationToken cancellationToken)
    {
        // No Dead-End Rule: if no plausible specific proper title could be extracted, return null to hand off to Tier 3 RAG.
        if (!AiIntentClassifier.TryExtractDirectGameTitle(kind, question, out var rawTitle))
            return null;

        var published = await LoadPublishedBoundedAsync(cancellationToken);
        var lookup = MatchPublishedTitle(published, rawTitle);

        if (lookup.Status == TitleMatchStatus.Ambiguous)
            return FormatAmbiguousResponse(rawTitle, lookup.Candidates ?? [], isEnglish);

        if (lookup.Status == TitleMatchStatus.NotFound || lookup.Game is null)
        {
            // Only return strict "not found" when the query genuinely named a specific game title (e.g., "GTA VI", "Secret Draft Title").
            // Otherwise return null so Tier 3 Hybrid RAG handles descriptive/open queries gracefully.
            return AiIntentClassifier.IsPlausibleDirectGameTitle(rawTitle)
                ? FormatGameNotFoundResponse(isEnglish)
                : null;
        }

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

            StandaloneDiscoveryKind.DirectGameRequirements => BuildValidatedResponse(
                FormatRequirementsAnswer(title, game, isEnglish), [verifiedSource], isEnglish),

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
        var maxGames = options?.MaxCatalogScanGames ?? AiOptions.DefaultMaxCatalogScanGames;
        return await KnowledgeCatalog
            .Project(catalog.Published().OrderBy(game => game.Title).ThenBy(game => game.Id).Take(maxGames))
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
        var maxGames = options?.MaxCatalogScanGames ?? AiOptions.DefaultMaxCatalogScanGames;
        var others = await KnowledgeCatalog
            .Project(catalog.Published().Where(item => item.Id != currentGame.Id))
            .Take(maxGames)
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
            var sharedText = FormatCategoriesForLanguage(shared, isEnglish);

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
                ? $"Categories: {FormatCategoriesForLanguage(game.Categories, isEnglish)}. "
                : $"Thể loại: {FormatCategoriesForLanguage(game.Categories, isEnglish)}. ")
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
            ? (isEnglish ? $"categories {FormatCategoriesForLanguage(game.Categories, isEnglish)}, " : $"thể loại {FormatCategoriesForLanguage(game.Categories, isEnglish)}, ")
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

        var categories = FormatCategoriesForLanguage(game.Categories, isEnglish);
        return isEnglish
            ? $"{title} belongs to the following active categories on GameVault: {categories}."
            : $"{title} thuộc thể loại: {categories}.";
    }

    private static string FormatCategoriesForLanguage(IReadOnlyList<string> categories, bool isEnglish) =>
        isEnglish
            ? BilingualGenreTaxonomy.FormatEnglishCategoryList(categories)
            : string.Join(", ", categories);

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

    private static string FormatRequirementsAnswer(string title, PublicGame game, bool isEnglish)
    {
        var min = SanitizeSpecText(game.MinimumRequirements);
        var rec = SanitizeSpecText(game.RecommendedRequirements);

        if (min.Length == 0 && rec.Length == 0)
        {
            return isEnglish
                ? $"{title} has not published specific system requirements yet. You can check its detail page on GameVault Store for the latest updates."
                : $"{title} hiện chưa cập nhật thông tin cấu hình máy chi tiết trên hệ thống. Bạn có thể xem thêm tại trang chi tiết trò chơi trên GameVault Store nhé.";
        }

        var parts = new List<string>(2);
        if (min.Length > 0)
            parts.Add(isEnglish ? $"Minimum: {min}" : $"Tối thiểu: {min}");
        if (rec.Length > 0)
            parts.Add(isEnglish ? $"Recommended: {rec}" : $"Đề nghị: {rec}");

        return isEnglish
            ? $"System requirements for {title} — {string.Join(" | ", parts)}."
            : $"Cấu hình yêu cầu của {title} — {string.Join(" | ", parts)}.";
    }

    private static string SanitizeSpecText(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var redacted = AiText.Redact(raw)
            .Replace("\r\n", ", ")
            .Replace('\n', ',')
            .Replace('\r', ',');
        // Replace slashes before letters (e.g. "Intel/AMD", "SSD/HDD") so RagChatService.IsUnsafeOutput never flags hardware specs as paths
        redacted = SpecSlashBeforeLetter().Replace(redacted, " - ");
        redacted = SpecMultiWhitespace().Replace(redacted, " ").Trim(' ', ',');
        if (redacted.Length > 360)
            redacted = redacted[..360].TrimEnd(' ', ',') + "...";
        return RagChatService.IsUnsafeOutput(redacted) ? string.Empty : redacted;
    }

    private static ChatResponse BuildValidatedResponse(string answer, IReadOnlyList<ChatSource> sources, bool isEnglish)
    {
        var trimmed = answer.Trim();
        if (trimmed.Length is 0 or > 1800 || RagChatService.IsUnsafeOutput(trimmed))
            return isEnglish ? NoContextEn : NoContextVi;

        foreach (var source in sources)
        {
            if (!IsValidSource(source))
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
        return IsValidSource(source) ? source : null;
    }

    private static bool IsValidSource(ChatSource source) =>
        !string.IsNullOrWhiteSpace(source.Title) &&
        source.Title.Length <= 200 &&
        ((source.SourceType == KnowledgeCatalog.Game && ValidGameUrl().IsMatch(source.Url)) ||
         (source.SourceType == KnowledgeCatalog.Guide && source.Url == "/store/games"));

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

    [GeneratedRegex(@"[/\\](?=[^\s\p{N}])")]
    private static partial Regex SpecSlashBeforeLetter();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpecMultiWhitespace();
}
