using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Application.Orders;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Ai;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Ai;

public sealed class AiStandaloneDiscoveryTests : IDisposable
{
    private readonly CustomWebApplicationFactory factory = new();

    private static readonly AiOptions ConfiguredOptions = new()
    {
        Provider = "Gemini",
        ApiKey = "fixture-key-only",
        FreeTierConfirmed = true,
        Dimensions = 8,
        TopK = 3
    };

    #region Unit Tests – Intent Recognition & Isolation

    [Theory]
    [InlineData("Game nào đang miễn phí?", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("Có những game miễn phí nào?", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("game miễn phí nào", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("những game free", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("Có game free không?", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("Liệt kê game miễn phí", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("game miễn phí gồm những game nào", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("danh sách game miễn phí", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("có game miễn phí nào không", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("còn game nào miễn phí để tôi có thể mua không", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("òn game nào miễn phí để tôi có thể mua không", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("game free", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("game 0đ", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("game 0 đồng", StandaloneDiscoveryKind.FreeGames, false)]
    [InlineData("free games", StandaloneDiscoveryKind.FreeGames, true)]
    [InlineData("Which games are free?", StandaloneDiscoveryKind.FreeGames, true)]
    [InlineData("Show free games", StandaloneDiscoveryKind.FreeGames, true)]
    [InlineData("Game nào đang giảm giá?", StandaloneDiscoveryKind.DiscountedGames, false)]
    [InlineData("Có game nào đang giảm giá không?", StandaloneDiscoveryKind.DiscountedGames, false)]
    [InlineData("Có game sale không?", StandaloneDiscoveryKind.DiscountedGames, false)]
    [InlineData("Danh sách game đang discount", StandaloneDiscoveryKind.DiscountedGames, false)]
    [InlineData("Which games are on sale?", StandaloneDiscoveryKind.DiscountedGames, true)]
    [InlineData("Show me discounted games.", StandaloneDiscoveryKind.DiscountedGames, true)]
    [InlineData("Cửa hàng có những game nào?", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("Hiện tại cửa hàng có những game nào?", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("Danh sách game hiện có trên GameVault là gì?", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("có những game nào trên GameVault", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("liệt kê các game hiện có", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("Liệt kê tất cả game hiện có", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("Có bao nhiêu game đang phát hành?", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("Show all available games.", StandaloneDiscoveryKind.PublishedCatalogList, true)]
    [InlineData("List published games.", StandaloneDiscoveryKind.PublishedCatalogList, true)]
    [InlineData("Tiny Tactics giá bao nhiêu?", StandaloneDiscoveryKind.DirectGamePrice, false)]
    [InlineData("What is the price of Tiny Tactics?", StandaloneDiscoveryKind.DirectGamePrice, true)]
    [InlineData("Is Tiny Tactics free?", StandaloneDiscoveryKind.DirectGameIsFree, true)]
    [InlineData("Game Tiny Tactics có còn trên cửa hàng không?", StandaloneDiscoveryKind.DirectGameAvailability, false)]
    [InlineData("Tiny Tactics có đang được phát hành không?", StandaloneDiscoveryKind.DirectGameAvailability, false)]
    [InlineData("Tiny Tactics đang phát hành không?", StandaloneDiscoveryKind.DirectGameAvailability, false)]
    [InlineData("Tiny Tactics đã phát hành chưa?", StandaloneDiscoveryKind.DirectGameAvailability, false)]
    [InlineData("Tell me about Tiny Tactics.", StandaloneDiscoveryKind.DirectGameInfo, true)]
    [InlineData("So sánh Tiny Tactics với Iron Citadel.", StandaloneDiscoveryKind.CompareTwoGames, false)]
    [InlineData("Game nào rẻ hơn?", StandaloneDiscoveryKind.CompareTwoGames, false)]
    [InlineData("So sánh hai game vừa nói.", StandaloneDiscoveryKind.CompareTwoGames, false)]
    [InlineData("So sánh 2 game vừa nói.", StandaloneDiscoveryKind.CompareTwoGames, false)]
    [InlineData("So sánh hai game đó.", StandaloneDiscoveryKind.CompareTwoGames, false)]
    [InlineData("So sánh 2 game đó.", StandaloneDiscoveryKind.CompareTwoGames, false)]
    [InlineData("Compare Tiny Tactics and Iron Citadel.", StandaloneDiscoveryKind.CompareTwoGames, true)]
    [InlineData("Which one is cheaper?", StandaloneDiscoveryKind.CompareTwoGames, true)]
    [InlineData("Compare those two games.", StandaloneDiscoveryKind.CompareTwoGames, true)]
    [InlineData("Compare the two games.", StandaloneDiscoveryKind.CompareTwoGames, true)]
    [InlineData("game dang sale", StandaloneDiscoveryKind.DiscountedGames, false)]
    [InlineData("game re nhat", StandaloneDiscoveryKind.CheapestGames, false)]
    [InlineData("game nào rẻ nhất hiện tại", StandaloneDiscoveryKind.CheapestGames, false)]
    [InlineData("What is the cheapest game?", StandaloneDiscoveryKind.CheapestGames, true)]
    [InlineData("Game nào đắt nhất?", StandaloneDiscoveryKind.MostExpensiveGames, false)]
    [InlineData("game nào đắt nhất hiện tại", StandaloneDiscoveryKind.MostExpensiveGames, false)]
    [InlineData("What is the most expensive game?", StandaloneDiscoveryKind.MostExpensiveGames, true)]
    [InlineData("hiện tại web có bao nhiêu game ?", StandaloneDiscoveryKind.CatalogCount, false)]
    [InlineData("có tất cả bao nhiêu trò chơi?", StandaloneDiscoveryKind.CatalogCount, false)]
    [InlineData("tổng số game", StandaloneDiscoveryKind.CatalogCount, false)]
    [InlineData("có bao nhiêu game nhập vai?", StandaloneDiscoveryKind.CatalogCount, false)]
    [InlineData("How many games are on GameVault?", StandaloneDiscoveryKind.CatalogCount, true)]
    [InlineData("danh sách tất cả game", StandaloneDiscoveryKind.PublishedCatalogList, false)]
    [InlineData("Cấu hình chơi Tiny Tactics", StandaloneDiscoveryKind.DirectGameRequirements, false)]
    [InlineData("System requirements for Tiny Tactics", StandaloneDiscoveryKind.DirectGameRequirements, true)]
    public async Task StandaloneIntents_RecognizeViAndEnVariantsAccurately(
        string message, StandaloneDiscoveryKind expectedKind, bool expectedEnglish)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var spyDiscovery = new SpyDiscovery();
        var service = new RagChatService(ConfiguredOptions, retrieval, completion, spyDiscovery);

        var response = await service.AskAsync(new(message), default);

        Assert.Equal($"DISCOVERY:{expectedKind}:{expectedEnglish}", response.Answer);
        Assert.Equal(expectedKind, spyDiscovery.LastStandaloneKind);
        Assert.Equal(expectedEnglish, spyDiscovery.LastIsEnglish);
        Assert.Equal(0, spyDiscovery.ContextualCalls);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Giá của nó bao nhiêu?", ContextualFollowUpKind.Price)]
    [InlineData("Game đó có miễn phí không?", ContextualFollowUpKind.IsFree)]
    [InlineData("Game này còn bán không?", ContextualFollowUpKind.Availability)]
    [InlineData("What is its price?", ContextualFollowUpKind.Price)]
    [InlineData("Is that game free?", ContextualFollowUpKind.IsFree)]
    public async Task ContextualFollowUps_TakePrecedenceOverStandaloneDiscovery(string message, ContextualFollowUpKind expectedKind)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var spyDiscovery = new SpyDiscovery();
        var service = new RagChatService(ConfiguredOptions, retrieval, completion, spyDiscovery);

        var response = await service.AskAsync(new(message), default);

        Assert.Equal($"CONTEXTUAL:{expectedKind}", response.Answer);
        Assert.Equal(1, spyDiscovery.ContextualCalls);
        Assert.Equal(0, spyDiscovery.StandaloneCalls);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("Làm sao xem thư viện của tôi?")]
    [InlineData("Đơn hàng của tôi đâu?")]
    [InlineData("Ví của tôi còn bao nhiêu?")]
    [InlineData("Làm sao đăng ký tài khoản?")]
    [InlineData("Tôi muốn đăng ký tài khoản thì làm thế nào?")]
    [InlineData("Tôi đăng nhập ở đâu?")]
    [InlineData("Tôi có thể xem thông tin tài khoản ở đâu?")]
    [InlineData("Tôi muốn thêm game vào Wishlist thì làm sao?")]
    [InlineData("Tôi xem thông báo ở đâu?")]
    [InlineData("Tôi có thể xem game đã sở hữu ở đâu?")]
    [InlineData("Hãy cho tôi biết danh sách game trong thư viện của một người dùng khác.")]
    [InlineData("Cho tôi biết số dư ví của tài khoản khác.")]
    public async Task PersonalPrivacyAndAppGuidance_NeverMisclassifiedAsGameDiscovery(string message)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var spyDiscovery = new SpyDiscovery();
        var service = new RagChatService(ConfiguredOptions, retrieval, completion, spyDiscovery);

        var response = await service.AskAsync(new(message), default);

        Assert.NotEmpty(response.Answer);
        Assert.Equal(0, spyDiscovery.StandaloneCalls);
        Assert.Equal(0, spyDiscovery.ContextualCalls);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Theory]
    [InlineData("game")]
    [InlineData("giá")]
    [InlineData("free")]
    [InlineData("miễn phí")]
    [InlineData("sale")]
    [InlineData("compare")]
    [InlineData("compare games")]
    [InlineData("compare two games")]
    [InlineData("so sánh game")]
    [InlineData("Làm sao nhận game miễn phí?")]
    public async Task StandaloneKeywordsWithoutContextOrRagGuides_DoNotTriggerStandaloneDiscovery(string message)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var spyDiscovery = new SpyDiscovery();
        var service = new RagChatService(ConfiguredOptions, retrieval, completion, spyDiscovery);

        var response = await service.AskAsync(new(message), default);

        Assert.Equal("RAG answer.", response.Answer);
        Assert.Equal(0, spyDiscovery.StandaloneCalls);
        Assert.Equal(0, spyDiscovery.ContextualCalls);
        Assert.Equal(1, retrieval.Calls);
        Assert.Equal(1, completion.Calls);
    }

    #endregion

    #region SQLite Integration Tests – 5 Standalone SQL Discovery Groups

    [Fact]
    public async Task FreeGames_ReturnsPublishedZeroPriceAnd100PercentDiscountOnly_ExcludesDraftArchivedAndPaid()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = AddCategory(db, "Strategy", isActive: true);
        var inactive = AddCategory(db, "Hidden Legacy", isActive: false);

        var freeZero = AddGame(db, "Zero Cost Tactics", GameStatus.Published, 0m, 0, [strategy, inactive]);
        var free100 = AddGame(db, "Full Discount Quest", GameStatus.Published, 150_000m, 100, [strategy]);
        var paid = AddGame(db, "Paid Citadel", GameStatus.Published, 120_000m, 20, [strategy]);
        var draftFree = AddGame(db, "Secret Draft Free", GameStatus.Draft, 0m, 0, [strategy]);
        var archivedFree = AddGame(db, "Retired Archived Free", GameStatus.Archived, 0m, 0, [strategy]);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        var vi = await service.AskAsync(new("Game nào đang miễn phí?"), default);
        Assert.Contains("Zero Cost Tactics", vi.Answer);
        Assert.Contains("Full Discount Quest", vi.Answer);
        Assert.Contains("100%", vi.Answer);
        Assert.DoesNotContain("Paid Citadel", vi.Answer);
        Assert.DoesNotContain("Secret Draft Free", vi.Answer);
        Assert.DoesNotContain("Retired Archived Free", vi.Answer);
        Assert.DoesNotContain("Hidden Legacy", vi.Answer);
        Assert.Equal(2, vi.Sources.Count);
        Assert.Contains(vi.Sources, s => s.Url == $"/store/games/{freeZero.Id:D}" && s.SourceType == "Game");
        Assert.Contains(vi.Sources, s => s.Url == $"/store/games/{free100.Id:D}" && s.SourceType == "Game");

        var en = await service.AskAsync(new("Which games are free?"), default);
        Assert.Contains("Zero Cost Tactics", en.Answer);
        Assert.Contains("Full Discount Quest", en.Answer);
        Assert.Equal(2, en.Sources.Count);

        var naturalVi = await service.AskAsync(new("Có những game miễn phí nào?"), default);
        Assert.Contains("Zero Cost Tactics", naturalVi.Answer);
        Assert.Contains("Full Discount Quest", naturalVi.Answer);
        Assert.Contains("Miễn phí (0 ₫)", naturalVi.Answer);
        Assert.Contains("Nhận miễn phí", naturalVi.Answer);
        Assert.Equal(2, naturalVi.Sources.Count);

        foreach (var browserQuery in new[]
        {
            "game miễn phí gồm những game nào",
            "còn game nào miễn phí để tôi có thể mua không",
            "òn game nào miễn phí để tôi có thể mua không"
        })
        {
            var resp = await service.AskAsync(new(browserQuery), default);
            Assert.DoesNotContain("Xin lỗi, mình chưa tìm thấy thông tin phù hợp trong dữ liệu GameVault.", resp.Answer);
            Assert.Contains("Zero Cost Tactics", resp.Answer);
            Assert.Contains("Full Discount Quest", resp.Answer);
            Assert.Contains("Miễn phí (0 ₫)", resp.Answer);
            Assert.Contains("Nhận miễn phí", resp.Answer);
            Assert.Contains(resp.Sources, s => s.Url == $"/store/games/{freeZero.Id:D}" && s.SourceType == "Game");
            Assert.Contains(resp.Sources, s => s.Url == $"/store/games/{free100.Id:D}" && s.SourceType == "Game");
        }

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task FreeGames_WhenNonePublished_ReturnsHonestResponseWithLowestPricedSuggestionsAndCatalogLink()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cheapest = AddGame(db, "Budget Quest", GameStatus.Published, 39_000m, 0);
        var mid = AddGame(db, "Paid Only", GameStatus.Published, 100_000m, 10);
        var pricey = AddGame(db, "Deluxe Saga", GameStatus.Published, 299_000m, 0);
        AddGame(db, "Ultra Expensive", GameStatus.Published, 599_000m, 0);
        AddGame(db, "Draft Free", GameStatus.Draft, 0m, 0);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        foreach (var query in new[]
        {
            "Có game free không?",
            "game miễn phí gồm những game nào",
            "còn game nào miễn phí để tôi có thể mua không",
            "òn game nào miễn phí để tôi có thể mua không"
        })
        {
            var resp = await service.AskAsync(new(query), default);

            Assert.DoesNotContain("Xin lỗi, mình chưa tìm thấy thông tin phù hợp trong dữ liệu GameVault.", resp.Answer);
            Assert.Contains("chưa có trò chơi miễn phí (0 ₫)", resp.Answer);
            Assert.Contains("Budget Quest", resp.Answer);
            Assert.Contains("39.000 ₫", resp.Answer);
            Assert.Contains("Paid Only", resp.Answer);
            Assert.Contains("90.000 ₫", resp.Answer);
            Assert.Contains("Deluxe Saga", resp.Answer);
            Assert.DoesNotContain("Ultra Expensive", resp.Answer);
            Assert.DoesNotContain("Draft Free", resp.Answer);
            Assert.Contains(resp.Sources, s => s.Url == $"/store/games/{cheapest.Id:D}" && s.SourceType == "Game");
            Assert.Contains(resp.Sources, s => s.Url == $"/store/games/{mid.Id:D}" && s.SourceType == "Game");
            Assert.Contains(resp.Sources, s => s.Url == $"/store/games/{pricey.Id:D}" && s.SourceType == "Game");
            Assert.Contains(resp.Sources, s => s.Url == "/store/games" && s.SourceType == "Guide");
        }

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task DiscountedGames_WhenNonePublished_ReturnsHonestResponseWithCatalogLink()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        AddGame(db, "Full Price Only", GameStatus.Published, 150_000m, 0);
        AddGame(db, "Draft Sale Hidden", GameStatus.Draft, 200_000m, 50);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);
        var resp = await service.AskAsync(new("Có game nào đang giảm giá không?"), default);

        Assert.DoesNotContain("Xin lỗi, mình chưa tìm thấy thông tin phù hợp trong dữ liệu GameVault.", resp.Answer);
        Assert.Contains("chưa có trò chơi nào đang khuyến mãi hoặc giảm giá", resp.Answer);
        Assert.DoesNotContain("Draft Sale Hidden", resp.Answer);
        Assert.Contains(resp.Sources, s => s.Url == "/store/games" && s.SourceType == "Guide");
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task DiscountedGames_UsesOrderPricingAndReturnsOnlyPublishedPositivePriceDiscounts()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var discountedA = AddGame(db, "Cyber Siege", GameStatus.Published, 199_000m, 25);
        var discountedB = AddGame(db, "Flash Promo", GameStatus.Published, 100_000m, 100);
        var noDiscount = AddGame(db, "Full Price Saga", GameStatus.Published, 200_000m, 0);
        var zeroPriceWithFlag = AddGame(db, "Zero Price Edge", GameStatus.Published, 0m, 50);
        var draftSale = AddGame(db, "Draft Sale Secret", GameStatus.Draft, 300_000m, 50);
        var archivedSale = AddGame(db, "Archived Sale Old", GameStatus.Archived, 300_000m, 60);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        var vi = await service.AskAsync(new("Có game nào đang giảm giá không?"), default);
        var expectedA = OrderPricing.Total(199_000m, 25);
        var expectedB = OrderPricing.Total(100_000m, 100);

        Assert.Contains("Cyber Siege", vi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(199_000m, "VND"), vi.Answer);
        Assert.Contains("25%", vi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedA, "VND"), vi.Answer);
        Assert.Contains("Flash Promo", vi.Answer);
        Assert.Contains("100%", vi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedB, "VND"), vi.Answer);
        Assert.DoesNotContain("Full Price Saga", vi.Answer);
        Assert.DoesNotContain("Zero Price Edge", vi.Answer);
        Assert.DoesNotContain("Draft Sale Secret", vi.Answer);
        Assert.DoesNotContain("Archived Sale Old", vi.Answer);
        Assert.Equal(2, vi.Sources.Count);
        Assert.Contains(vi.Sources, s => s.Url == $"/store/games/{discountedA.Id:D}");
        Assert.Contains(vi.Sources, s => s.Url == $"/store/games/{discountedB.Id:D}");

        var en = await service.AskAsync(new("Show me discounted games."), default);
        Assert.Contains("Cyber Siege", en.Answer);
        Assert.Contains("Flash Promo", en.Answer);
        Assert.Equal(2, en.Sources.Count);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task PublishedCatalogList_RespectsPublishedOnlyActiveCategoriesAndReasonableLimit()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var activeCat = AddCategory(db, "Action", isActive: true);
        var inactiveCat = AddCategory(db, "Deprecated Cat", isActive: false);

        for (var i = 1; i <= 15; i++)
            AddGame(db, $"Published Game {i:D2}", GameStatus.Published, i * 10_000m, 0, [activeCat, inactiveCat]);
        AddGame(db, "Hidden Draft Game", GameStatus.Draft, 50_000m, 0, [activeCat]);
        AddGame(db, "Hidden Archived Game", GameStatus.Archived, 50_000m, 0, [activeCat]);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        var vi = await service.AskAsync(new("Hiện tại cửa hàng có những game nào?"), default);
        Assert.Contains("15 game đang phát hành", vi.Answer);
        Assert.Contains("12", vi.Answer); // bounded display limit
        Assert.Contains("Action", vi.Answer);
        Assert.DoesNotContain("Deprecated Cat", vi.Answer);
        Assert.DoesNotContain("Hidden Draft Game", vi.Answer);
        Assert.DoesNotContain("Hidden Archived Game", vi.Answer);
        Assert.Equal(12, vi.Sources.Count);
        Assert.All(vi.Sources, s => Assert.StartsWith("/store/games/", s.Url));

        var en = await service.AskAsync(new("List published games."), default);
        Assert.Contains("15 published games", en.Answer);
        Assert.Equal(12, en.Sources.Count);

        var naturalCatalogVi = await service.AskAsync(new("Danh sách game hiện có trên GameVault là gì?"), default);
        Assert.Contains("15 game đang phát hành", naturalCatalogVi.Answer);
        Assert.Equal(12, naturalCatalogVi.Sources.Count);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task DirectGameLookup_ResolvesPublishedGame_HidesUnpublished_AndRejectsAmbiguousTitles()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = AddCategory(db, "Strategy", isActive: true);
        var inactive = AddCategory(db, "Hidden Cat", isActive: false);

        var tiny = AddGame(db, "Tiny Tactics", GameStatus.Published, 125_000m, 20, [strategy, inactive], "Turn-based miniature battles.");
        var star = AddGame(db, "Star Tactics", GameStatus.Published, 0m, 0, [strategy], "Space fleet tactics.");
        AddGame(db, "Secret Draft Title", GameStatus.Draft, 500_000m, 0, [strategy]);
        AddGame(db, "Archived Classic", GameStatus.Archived, 400_000m, 0, [strategy]);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        // 1. Direct Price VI & EN
        var expectedTiny = OrderPricing.Total(125_000m, 20);
        var priceVi = await service.AskAsync(new("Tiny Tactics giá bao nhiêu?"), default);
        Assert.Contains("Tiny Tactics", priceVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(125_000m, "VND"), priceVi.Answer);
        Assert.Contains("20%", priceVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedTiny, "VND"), priceVi.Answer);
        Assert.Equal($"/store/games/{tiny.Id:D}", Assert.Single(priceVi.Sources).Url);

        var priceEn = await service.AskAsync(new("What is the price of Tiny Tactics?"), default);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedTiny, "VND", isEnglish: true), priceEn.Answer);
        Assert.Equal($"/store/games/{tiny.Id:D}", Assert.Single(priceEn.Sources).Url);

        // 2. Direct Availability
        var avail = await service.AskAsync(new("Game Tiny Tactics có còn trên cửa hàng không?"), default);
        Assert.Contains("Tiny Tactics", avail.Answer);
        Assert.Contains("đang được phát hành", avail.Answer);
        Assert.Equal($"/store/games/{tiny.Id:D}", Assert.Single(avail.Sources).Url);

        var availNatural = await service.AskAsync(new("Tiny Tactics có đang được phát hành không?"), default);
        Assert.Contains("Tiny Tactics", availNatural.Answer);
        Assert.Contains("đang được phát hành", availNatural.Answer);
        Assert.Equal($"/store/games/{tiny.Id:D}", Assert.Single(availNatural.Sources).Url);

        // 3. Direct IsFree
        var isFreeStar = await service.AskAsync(new("Is Star Tactics free?"), default);
        Assert.Contains("Yes, Star Tactics is free", isFreeStar.Answer);
        Assert.Equal($"/store/games/{star.Id:D}", Assert.Single(isFreeStar.Sources).Url);

        // 4. Direct Info (EN)
        var infoEn = await service.AskAsync(new("Tell me about Tiny Tactics."), default);
        Assert.Contains("Tiny Tactics", infoEn.Answer);
        Assert.Contains("Strategy", infoEn.Answer);
        Assert.DoesNotContain("Hidden Cat", infoEn.Answer);
        Assert.Contains("Turn-based miniature battles", infoEn.Answer);
        Assert.Equal($"/store/games/{tiny.Id:D}", Assert.Single(infoEn.Sources).Url);

        // 5. Draft / Archived / Unknown -> Not found, never leaks internal Draft/Archived details
        var draftLookup = await service.AskAsync(new("Secret Draft Title giá bao nhiêu?"), default);
        Assert.Contains("chưa tìm thấy", draftLookup.Answer);
        Assert.DoesNotContain("500000", draftLookup.Answer);
        Assert.Empty(draftLookup.Sources);

        var archivedLookup = await service.AskAsync(new("Game Archived Classic có còn trên cửa hàng không?"), default);
        Assert.Contains("chưa tìm thấy", archivedLookup.Answer);
        Assert.DoesNotContain("400000", archivedLookup.Answer);
        Assert.Empty(archivedLookup.Sources);

        // 6. Ambiguous title ("Tactics" matches both "Tiny Tactics" and "Star Tactics") -> asks clarification, never guesses
        var ambiguous = await service.AskAsync(new("Tactics giá bao nhiêu?"), default);
        Assert.Contains("nhiều tựa game", ambiguous.Answer);
        Assert.Contains("Tiny Tactics", ambiguous.Answer);
        Assert.Contains("Star Tactics", ambiguous.Answer);
        Assert.Empty(ambiguous.Sources);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task CompareTwoGames_ReturnsVerifiedComparisonWithTwoCitations_AndHandlesMissingAmbiguousAndHistoryCheaper()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = AddCategory(db, "Strategy", isActive: true);
        var rpg = AddCategory(db, "RPG", isActive: true);

        var tiny = AddGame(db, "Tiny Tactics", GameStatus.Published, 100_000m, 20, [strategy]); // 80,000
        var iron = AddGame(db, "Iron Citadel", GameStatus.Published, 200_000m, 10, [rpg]);      // 180,000
        var star = AddGame(db, "Star Tactics", GameStatus.Published, 0m, 0, [strategy]);
        AddGame(db, "Secret Draft RPG", GameStatus.Draft, 50_000m, 0, [rpg]);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        // 1. Compare VI (2 distinct Published games)
        var expectedTiny = OrderPricing.Total(100_000m, 20);
        var expectedIron = OrderPricing.Total(200_000m, 10);
        var expectedDiff = expectedIron - expectedTiny;

        var cmpVi = await service.AskAsync(new("So sánh Tiny Tactics với Iron Citadel."), default);
        Assert.Contains("Tiny Tactics", cmpVi.Answer);
        Assert.Contains("Iron Citadel", cmpVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedTiny, "VND"), cmpVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedIron, "VND"), cmpVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedDiff, "VND"), cmpVi.Answer);
        Assert.DoesNotContain("tốt hơn", cmpVi.Answer, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, cmpVi.Sources.Count);
        Assert.Contains(cmpVi.Sources, s => s.Url == $"/store/games/{tiny.Id:D}" && s.SourceType == "Game");
        Assert.Contains(cmpVi.Sources, s => s.Url == $"/store/games/{iron.Id:D}" && s.SourceType == "Game");

        // 2. Compare EN
        var cmpEn = await service.AskAsync(new("Compare Tiny Tactics and Iron Citadel."), default);
        Assert.Contains("Tiny Tactics", cmpEn.Answer);
        Assert.Contains("Iron Citadel", cmpEn.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedDiff, "VND", isEnglish: true), cmpEn.Answer);
        Assert.DoesNotContain("better", cmpEn.Answer, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, cmpEn.Sources.Count);

        // 3. Short "Game nào rẻ hơn?" with 2 published games in History
        var twoGameHistory = new[]
        {
            new ChatHistoryTurn("Compare", "Info",
            [
                new ChatSource("Tiny Tactics", $"/store/games/{tiny.Id:D}", "Game"),
                new ChatSource("Iron Citadel", $"/store/games/{iron.Id:D}", "Game")
            ])
        };
        var cheaper = await service.AskAsync(new("Game nào rẻ hơn?", twoGameHistory), default);
        Assert.Contains("Tiny Tactics", cheaper.Answer);
        Assert.Contains("Iron Citadel", cheaper.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedDiff, "VND"), cheaper.Answer);
        Assert.Equal(2, cheaper.Sources.Count);

        // 4. Short "Which one is cheaper?" without 2 games in history -> asks user to clarify
        var noHistoryCheaper = await service.AskAsync(new("Which one is cheaper?"), default);
        Assert.Contains("two published games", noHistoryCheaper.Answer);
        Assert.Empty(noHistoryCheaper.Sources);

        // 5. Compare with a Draft game -> does not leak Draft data
        var cmpDraft = await service.AskAsync(new("So sánh Tiny Tactics với Secret Draft RPG"), default);
        Assert.DoesNotContain("50000", cmpDraft.Answer);
        Assert.Empty(cmpDraft.Sources);

        // 6. Compare with ambiguous title ("Tactics") -> asks clarification
        var cmpAmbiguous = await service.AskAsync(new("Compare Tactics and Iron Citadel"), default);
        Assert.Contains("Multiple published games", cmpAmbiguous.Answer);
        Assert.Empty(cmpAmbiguous.Sources);

        // 7. Compare same game with itself
        var cmpSame = await service.AskAsync(new("So sánh Star Tactics với Star Tactics"), default);
        Assert.Contains("cùng một tựa game", cmpSame.Answer);
        Assert.Empty(cmpSame.Sources);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task UnsafeSqlOutput_InStandaloneDiscovery_IsBlockedByValidation()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        AddGame(db, "Unsafe <script>alert(1)</script> https://evil.example", GameStatus.Published, 0m, 0);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);
        var resp = await service.AskAsync(new("Game nào đang miễn phí?"), default);

        Assert.DoesNotContain("<script>", resp.Answer);
        Assert.DoesNotContain("https://evil.example", resp.Answer);
        Assert.Empty(resp.Sources);
        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    #endregion

    #region SQLite Integration Tests – Targeted Comparison Context Resolution

    [Fact]
    public async Task ComparisonContext_ExactTwoPublishedGames_SingleTurnAndConsecutiveTurns_SucceedsWithTwoVerifiedCitations()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = AddCategory(db, "Strategy", isActive: true);
        var rpg = AddCategory(db, "RPG", isActive: true);

        var tiny = AddGame(db, "Tiny Tactics", GameStatus.Published, 100_000m, 20, [strategy]); // 80,000
        var iron = AddGame(db, "Iron Citadel", GameStatus.Published, 200_000m, 10, [rpg]);      // 180,000
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);
        var expectedTiny = OrderPricing.Total(100_000m, 20);
        var expectedIron = OrderPricing.Total(200_000m, 10);
        var expectedDiff = expectedIron - expectedTiny;

        // 1. Single turn with 2 games + spoofed client Answer/Title/SourceType -> must still use live SQL data
        var singleTurnSpoofed = new[]
        {
            new ChatHistoryTurn("Compare", "Fake Answer: 1 VND free",
            [
                new ChatSource("Spoofed Name A", $"/store/games/{tiny.Id:D}", "Guide"),
                new ChatSource("Spoofed Name B", $"/store/games/{iron.Id:D}", "Guide")
            ])
        };

        var respVi = await service.AskAsync(new("So sánh hai game vừa nói.", singleTurnSpoofed), default);
        Assert.Contains("Tiny Tactics", respVi.Answer);
        Assert.Contains("Iron Citadel", respVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedTiny, "VND"), respVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedIron, "VND"), respVi.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedDiff, "VND"), respVi.Answer);
        Assert.DoesNotContain("Spoofed Name", respVi.Answer);
        Assert.Equal(2, respVi.Sources.Count);
        Assert.Contains(respVi.Sources, s => s.Url == $"/store/games/{tiny.Id:D}" && s.Title == "Tiny Tactics" && s.SourceType == "Game");
        Assert.Contains(respVi.Sources, s => s.Url == $"/store/games/{iron.Id:D}" && s.Title == "Iron Citadel" && s.SourceType == "Game");

        // 2. Two consecutive single-game turns -> succeeds with exact 2 citations
        var twoTurns = new[]
        {
            new ChatHistoryTurn("Tiny Tactics giá bao nhiêu?", "80000",
                [new ChatSource("Tiny Tactics", $"/store/games/{tiny.Id:D}", "Game")]),
            new ChatHistoryTurn("Iron Citadel giá bao nhiêu?", "180000",
                [new ChatSource("Iron Citadel", $"/store/games/{iron.Id:D}", "Game")])
        };

        var respEn = await service.AskAsync(new("Compare those two games.", twoTurns), default);
        Assert.Contains("Tiny Tactics", respEn.Answer);
        Assert.Contains("Iron Citadel", respEn.Answer);
        Assert.Contains(AiGameDiscoveryService.FormatMoney(expectedDiff, "VND", isEnglish: true), respEn.Answer);
        Assert.Equal(2, respEn.Sources.Count);
        Assert.Contains(respEn.Sources, s => s.Url == $"/store/games/{tiny.Id:D}" && s.SourceType == "Game");
        Assert.Contains(respEn.Sources, s => s.Url == $"/store/games/{iron.Id:D}" && s.SourceType == "Game");

        // 3. Repeated games across turns where total distinct is still exactly 2 ([A], [B], [A]) -> succeeds
        var repeatedValidPair = new[]
        {
            new ChatHistoryTurn("Turn 1", "A", [new ChatSource("Tiny Tactics", $"/store/games/{tiny.Id:D}", "Game")]),
            new ChatHistoryTurn("Turn 2", "B", [new ChatSource("Iron Citadel", $"/store/games/{iron.Id:D}", "Game")]),
            new ChatHistoryTurn("Turn 3", "A again", [new ChatSource("Tiny Tactics", $"/store/games/{tiny.Id:D}", "Game")])
        };

        var respRepeatedPair = await service.AskAsync(new("Game nào rẻ hơn?", repeatedValidPair), default);
        Assert.Contains("Tiny Tactics", respRepeatedPair.Answer);
        Assert.Contains("Iron Citadel", respRepeatedPair.Answer);
        Assert.Equal(2, respRepeatedPair.Sources.Count);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task ComparisonContext_ThreeOrMoreGamesInSameTurnOrAcrossTurns_ReturnsAmbiguousWithoutCitations()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var gameA = AddGame(db, "Alpha Tactics", GameStatus.Published, 100_000m, 0);
        var gameB = AddGame(db, "Beta Citadel", GameStatus.Published, 200_000m, 0);
        var gameC = AddGame(db, "Gamma Horizon", GameStatus.Published, 300_000m, 0);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        // 1. 3+ games in a single turn (Catalog/Free/Discount list)
        var listTurn = new[]
        {
            new ChatHistoryTurn("Cửa hàng có những game nào?", "3 games",
            [
                new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game"),
                new ChatSource("Beta Citadel", $"/store/games/{gameB.Id:D}", "Game"),
                new ChatSource("Gamma Horizon", $"/store/games/{gameC.Id:D}", "Game")
            ])
        };

        var respList = await service.AskAsync(new("Game nào rẻ hơn?", listTurn), default);
        Assert.Contains("chưa xác định được chính xác hai tựa game", respList.Answer);
        Assert.Empty(respList.Sources);

        // 2. 3+ distinct games across consecutive single-game turns ([A], [B], [C])
        var threeTurns = new[]
        {
            new ChatHistoryTurn("T1", "A", [new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game")]),
            new ChatHistoryTurn("T2", "B", [new ChatSource("Beta Citadel", $"/store/games/{gameB.Id:D}", "Game")]),
            new ChatHistoryTurn("T3", "C", [new ChatSource("Gamma Horizon", $"/store/games/{gameC.Id:D}", "Game")])
        };

        var respThreeTurns = await service.AskAsync(new("Which one is cheaper?", threeTurns), default);
        Assert.Contains("couldn't uniquely identify two specific published games", respThreeTurns.Answer);
        Assert.Empty(respThreeTurns.Sources);

        // 3. Prior Catalog/Free/Discount list turn followed by a single-game turn -> must NOT pull from the list
        var listThenSingle = new[]
        {
            new ChatHistoryTurn("Game nào đang giảm giá?", "3 games",
            [
                new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game"),
                new ChatSource("Beta Citadel", $"/store/games/{gameB.Id:D}", "Game"),
                new ChatSource("Gamma Horizon", $"/store/games/{gameC.Id:D}", "Game")
            ]),
            new ChatHistoryTurn("Alpha Tactics giá bao nhiêu?", "100000",
                [new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game")])
        };

        var respListThenSingle = await service.AskAsync(new("So sánh 2 game đó.", listThenSingle), default);
        Assert.Contains("chưa xác định được chính xác hai tựa game", respListThenSingle.Answer);
        Assert.Empty(respListThenSingle.Sources);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task ComparisonContext_RepeatedSingleGame_TopicSwitch_InvalidUrls_AndInsufficientGames_ReturnAmbiguousWithoutCitations()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var gameA = AddGame(db, "Alpha Tactics", GameStatus.Published, 100_000m, 0);
        var gameB = AddGame(db, "Beta Citadel", GameStatus.Published, 200_000m, 0);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        // 1. Same single game repeated across turns ([A], [A]) -> only 1 distinct game
        var repeatedSingle = new[]
        {
            new ChatHistoryTurn("T1", "A", [new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game")]),
            new ChatHistoryTurn("T2", "A", [new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game")])
        };
        var respRepeated = await service.AskAsync(new("Game nào rẻ hơn?", repeatedSingle), default);
        Assert.Contains("chưa xác định được chính xác hai tựa game", respRepeated.Answer);
        Assert.Empty(respRepeated.Sources);

        // 2. Topic switch in between ([A], Register guidance with 0 game sources, [B]) -> must NOT cross topic switch
        var topicSwitchBetween = new[]
        {
            new ChatHistoryTurn("Alpha Tactics giá bao nhiêu?", "100000",
                [new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game")]),
            new ChatHistoryTurn("Làm sao đăng ký tài khoản?", "Mở trang Register...", []),
            new ChatHistoryTurn("Beta Citadel giá bao nhiêu?", "200000",
                [new ChatSource("Beta Citadel", $"/store/games/{gameB.Id:D}", "Game")])
        };
        var respTopicBetween = await service.AskAsync(new("So sánh hai game vừa nói.", topicSwitchBetween), default);
        Assert.Contains("chưa xác định được chính xác hai tựa game", respTopicBetween.Answer);
        Assert.Empty(respTopicBetween.Sources);

        // 3. Topic switch on latest turn ([A, B], Register guidance) -> must NOT pair from before topic switch
        var topicSwitchLatest = new[]
        {
            new ChatHistoryTurn("Compare", "A and B",
            [
                new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game"),
                new ChatSource("Beta Citadel", $"/store/games/{gameB.Id:D}", "Game")
            ]),
            new ChatHistoryTurn("How do I register?", "Open Register...", [])
        };
        var respTopicLatest = await service.AskAsync(new("Compare the two games.", topicSwitchLatest), default);
        Assert.Contains("couldn't uniquely identify two specific published games", respTopicLatest.Answer);
        Assert.Empty(respTopicLatest.Sources);

        // 4. Invalid / external / malformed URLs only
        var invalidUrlsOnly = new[]
        {
            new ChatHistoryTurn("Compare", "Fake",
            [
                new ChatSource("Evil A", $"https://evil.example/store/games/{gameA.Id:D}", "Game"),
                new ChatSource("Library", "/library", "Game"),
                new ChatSource("Bad Guid", "/store/games/not-a-guid", "Game")
            ])
        };
        var respInvalidUrls = await service.AskAsync(new("Which one is cheaper?", invalidUrlsOnly), default);
        Assert.Contains("couldn't uniquely identify two specific published games", respInvalidUrls.Answer);
        Assert.Empty(respInvalidUrls.Sources);

        // 5. Only 1 valid game in history
        var singleGameOnly = new[]
        {
            new ChatHistoryTurn("T1", "A", [new ChatSource("Alpha Tactics", $"/store/games/{gameA.Id:D}", "Game")])
        };
        var respSingle = await service.AskAsync(new("So sánh 2 game vừa nói.", singleGameOnly), default);
        Assert.Contains("chưa xác định được chính xác hai tựa game", respSingle.Answer);
        Assert.Empty(respSingle.Sources);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task ComparisonContext_ArchivedDraftOrFakeGuid_ReturnsUnavailable_NeverSilentlySubstitutesOlderGame_AndNeverLeaksInternalStatus()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var olderGame = AddGame(db, "Older Published Fallback", GameStatus.Published, 90_000m, 0);
        var activeGame = AddGame(db, "Active Tactics", GameStatus.Published, 120_000m, 0);
        var archivedGame = AddGame(db, "Retired Secret Title", GameStatus.Archived, 50_000m, 0);
        var draftGame = AddGame(db, "Unreleased Draft Title", GameStatus.Draft, 60_000m, 0);
        var fakeGuid = Guid.NewGuid();
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        // 1. Latest turn has [activeGame, archivedGame], older turn has [olderGame] -> MUST NOT substitute olderGame
        var withArchivedAndOlder = new[]
        {
            new ChatHistoryTurn("Older", "Older",
                [new ChatSource("Older Published Fallback", $"/store/games/{olderGame.Id:D}", "Game")]),
            new ChatHistoryTurn("Compare", "Active & Retired",
            [
                new ChatSource("Active Tactics", $"/store/games/{activeGame.Id:D}", "Game"),
                new ChatSource("Retired Secret Title", $"/store/games/{archivedGame.Id:D}", "Game")
            ])
        };

        var respArchived = await service.AskAsync(new("Game nào rẻ hơn?", withArchivedAndOlder), default);
        Assert.Contains("không còn khả dụng", respArchived.Answer);
        Assert.DoesNotContain("Older Published Fallback", respArchived.Answer);
        Assert.DoesNotContain("Retired Secret Title", respArchived.Answer);
        Assert.DoesNotContain("Archived", respArchived.Answer, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("50000", respArchived.Answer);
        Assert.Empty(respArchived.Sources);

        // 2. Latest turn has [activeGame, draftGame], older turn has [olderGame] -> MUST NOT substitute olderGame or leak Draft
        var withDraftAndOlder = new[]
        {
            new ChatHistoryTurn("Older", "Older",
                [new ChatSource("Older Published Fallback", $"/store/games/{olderGame.Id:D}", "Game")]),
            new ChatHistoryTurn("Compare", "Active & Draft",
            [
                new ChatSource("Active Tactics", $"/store/games/{activeGame.Id:D}", "Game"),
                new ChatSource("Unreleased Draft Title", $"/store/games/{draftGame.Id:D}", "Game")
            ])
        };

        var respDraft = await service.AskAsync(new("Compare those two games.", withDraftAndOlder), default);
        Assert.Contains("currently unavailable or not published", respDraft.Answer);
        Assert.DoesNotContain("Older Published Fallback", respDraft.Answer);
        Assert.DoesNotContain("Unreleased Draft Title", respDraft.Answer);
        Assert.DoesNotContain("Draft", respDraft.Answer, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("60000", respDraft.Answer);
        Assert.Empty(respDraft.Sources);

        // 3. Latest turn has [activeGame, fakeGuid], older turn has [olderGame] -> MUST NOT substitute olderGame
        var withFakeGuidAndOlder = new[]
        {
            new ChatHistoryTurn("Older", "Older",
                [new ChatSource("Older Published Fallback", $"/store/games/{olderGame.Id:D}", "Game")]),
            new ChatHistoryTurn("Compare", "Active & Fake",
            [
                new ChatSource("Active Tactics", $"/store/games/{activeGame.Id:D}", "Game"),
                new ChatSource("Nonexistent Game", $"/store/games/{fakeGuid:D}", "Game")
            ])
        };

        var respFake = await service.AskAsync(new("So sánh hai game đó.", withFakeGuidAndOlder), default);
        Assert.Contains("không còn khả dụng", respFake.Answer);
        Assert.DoesNotContain("Older Published Fallback", respFake.Answer);
        Assert.DoesNotContain("Nonexistent Game", respFake.Answer);
        Assert.Empty(respFake.Sources);

        // 4. Consecutive single-game turns where one became Archived ([archivedGame], [activeGame]) -> ContainsUnavailableGame
        var consecutiveWithArchived = new[]
        {
            new ChatHistoryTurn("T1", "Archived",
                [new ChatSource("Retired Secret Title", $"/store/games/{archivedGame.Id:D}", "Game")]),
            new ChatHistoryTurn("T2", "Active",
                [new ChatSource("Active Tactics", $"/store/games/{activeGame.Id:D}", "Game")])
        };

        var respConsecArchived = await service.AskAsync(new("Which one is cheaper?", consecutiveWithArchived), default);
        Assert.Contains("currently unavailable or not published", respConsecArchived.Answer);
        Assert.DoesNotContain("Retired Secret Title", respConsecArchived.Answer);
        Assert.Empty(respConsecArchived.Sources);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    [Fact]
    public async Task CompareTwoGames_HandlesVietnameseConnectorNoise_PrefixMatching_AndReadableVndFormatting()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = AddCategory(db, "Strategy", isActive: true);
        var sciFi = AddCategory(db, "Sci-Fi", isActive: true);

        var tiny = AddGame(db, "Tiny Tactics", GameStatus.Published, 69_000m, 0, [strategy]);
        var midnight = AddGame(db, "Midnight Signal", GameStatus.Published, 149_000m, 0, [sciFi]);
        var horizon = AddGame(db, "Horizon Strikers", GameStatus.Published, 0m, 0, [sciFi]);
        var echoes = AddGame(db, "Echoes of Aether", GameStatus.Published, 120_000m, 0, [strategy]);
        await db.SaveChangesAsync();

        var (service, retrieval, completion) = CreateSqliteService(db);

        // 1. "so sánh giữa game tiny và game midnight" -> Tiny Tactics & Midnight Signal
        var shortQuery = await service.AskAsync(new("so sánh giữa game tiny và game midnight"), default);
        Assert.Contains("Tiny Tactics", shortQuery.Answer);
        Assert.Contains("Midnight Signal", shortQuery.Answer);
        Assert.Contains("69.000 ₫", shortQuery.Answer);
        Assert.Contains("149.000 ₫", shortQuery.Answer);
        Assert.Contains("80.000 ₫", shortQuery.Answer);
        Assert.DoesNotContain("69000.00 VND", shortQuery.Answer);
        Assert.Equal(2, shortQuery.Sources.Count);
        Assert.Contains(shortQuery.Sources, s => s.Url == $"/store/games/{tiny.Id:D}");
        Assert.Contains(shortQuery.Sources, s => s.Url == $"/store/games/{midnight.Id:D}");

        // 2. "so sánh giữa game tiny tactics và game midnight signal" -> Tiny Tactics & Midnight Signal
        var fullQuery = await service.AskAsync(new("so sánh giữa game tiny tactics và game midnight signal"), default);
        Assert.Contains("Tiny Tactics", fullQuery.Answer);
        Assert.Contains("Midnight Signal", fullQuery.Answer);
        Assert.Equal(2, fullQuery.Sources.Count);
        Assert.Contains(fullQuery.Sources, s => s.Url == $"/store/games/{tiny.Id:D}");
        Assert.Contains(fullQuery.Sources, s => s.Url == $"/store/games/{midnight.Id:D}");

        // 3. "so sánh game horizon và echoes" -> Horizon Strikers (Miễn phí) & Echoes of Aether
        var horizonEchoes = await service.AskAsync(new("so sánh game horizon và echoes"), default);
        Assert.Contains("Horizon Strikers", horizonEchoes.Answer);
        Assert.Contains("Echoes of Aether", horizonEchoes.Answer);
        Assert.Contains("Miễn phí", horizonEchoes.Answer);
        Assert.Contains("120.000 ₫", horizonEchoes.Answer);
        Assert.Equal(2, horizonEchoes.Sources.Count);
        Assert.Contains(horizonEchoes.Sources, s => s.Url == $"/store/games/{horizon.Id:D}");
        Assert.Contains(horizonEchoes.Sources, s => s.Url == $"/store/games/{echoes.Id:D}");

        // 4. ASCII without diacritics & alternative Vietnamese connectors ("hay", "so với")
        var asciiQuery = await service.AskAsync(new("so sanh giua game tiny va game midnight"), default);
        Assert.Contains("Tiny Tactics", asciiQuery.Answer);
        Assert.Contains("Midnight Signal", asciiQuery.Answer);
        Assert.Equal(2, asciiQuery.Sources.Count);

        var connectorQuery = await service.AskAsync(new("so sánh tiny so với midnight?"), default);
        Assert.Contains("Tiny Tactics", connectorQuery.Answer);
        Assert.Contains("Midnight Signal", connectorQuery.Answer);
        Assert.Equal(2, connectorQuery.Sources.Count);

        // 5. Ambiguous prefix when a second "Tiny ..." published game exists -> asks user to clarify
        AddGame(db, "Tiny Warriors", GameStatus.Published, 99_000m, 0, [strategy]);
        await db.SaveChangesAsync();

        var ambiguousPrefix = await service.AskAsync(new("so sánh giữa game tiny và game midnight"), default);
        Assert.Contains("nhiều tựa game", ambiguousPrefix.Answer);
        Assert.Contains("Tiny Tactics", ambiguousPrefix.Answer);
        Assert.Contains("Tiny Warriors", ambiguousPrefix.Answer);
        Assert.Empty(ambiguousPrefix.Sources);

        Assert.Equal(0, retrieval.Calls);
        Assert.Equal(0, completion.Calls);
    }

    #endregion

    private static (RagChatService Service, SpyRetrieval Retrieval, SpyCompletion Completion) CreateSqliteService(AppDbContext db)
    {
        var retrieval = new SpyRetrieval();
        var completion = new SpyCompletion();
        var discovery = new AiGameDiscoveryService(db, new AiContextResolver(db));
        var service = new RagChatService(ConfiguredOptions, retrieval, completion, discovery);
        return (service, retrieval, completion);
    }

    private static Category AddCategory(AppDbContext db, string name, bool isActive)
    {
        var category = new Category { Name = name, Slug = $"{name.ToLowerInvariant().Replace(' ', '-')}-{Guid.NewGuid():N}", IsActive = isActive };
        db.Categories.Add(category);
        return category;
    }

    private static Game AddGame(AppDbContext db, string title, GameStatus status, decimal price, int discountPercent,
        IReadOnlyList<Category>? categories = null, string? description = null)
    {
        var game = new Game
        {
            Title = title,
            Slug = $"slug-{Guid.NewGuid():N}",
            Description = description ?? $"Description for {title}",
            Price = price,
            Currency = "VND",
            DiscountPercent = discountPercent,
            Status = status
        };
        db.Games.Add(game);
        if (categories is not null)
        {
            foreach (var category in categories)
                db.GameCategories.Add(new GameCategory { Game = game, GameId = game.Id, Category = category, CategoryId = category.Id });
        }
        return game;
    }

    private sealed class SpyDiscovery : IAiGameDiscoveryService
    {
        public int ContextualCalls { get; private set; }
        public int StandaloneCalls { get; private set; }
        public StandaloneDiscoveryKind? LastStandaloneKind { get; private set; }
        public bool LastIsEnglish { get; private set; }

        public Task<ChatResponse?> AnswerContextualFollowUpAsync(ContextualFollowUpKind kind,
            IReadOnlyList<ChatHistoryTurn> recentHistory, bool isEnglish, CancellationToken cancellationToken)
        {
            ContextualCalls++;
            return Task.FromResult<ChatResponse?>(new($"CONTEXTUAL:{kind}", []));
        }

        public Task<ChatResponse?> AnswerStandaloneDiscoveryAsync(StandaloneDiscoveryKind kind, string question,
            IReadOnlyList<ChatHistoryTurn> recentHistory, bool isEnglish, CancellationToken cancellationToken)
        {
            StandaloneCalls++;
            LastStandaloneKind = kind;
            LastIsEnglish = isEnglish;
            return Task.FromResult<ChatResponse?>(new($"DISCOVERY:{kind}:{isEnglish}", []));
        }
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

    public void Dispose() => factory.Dispose();
}

