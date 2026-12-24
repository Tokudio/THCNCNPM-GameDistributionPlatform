using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Catalog;

public sealed class DiscountedPriceAndKpiTests : IDisposable
{
    private const string PublicGames = "/api/v1/games";
    private const string AdminGames = "/api/v1/admin/games";
    private readonly CustomWebApplicationFactory _factory = new();

    [Fact]
    public async Task PublicCatalogFiltersAndSortsByDiscountedPrice()
    {
        using var admin = await SignInAdminAsync();
        using var guest = _factory.CreateClient();

        // Game A: 500,000 VND - 50% = 250,000 VND
        var gameA = await CreateGameAsync(admin, "discounted-mid", 500_000m, 50, GameStatus.Published);
        // Game B: 350,000 VND - 0% = 350,000 VND
        var gameB = await CreateGameAsync(admin, "regular-high", 350_000m, 0, GameStatus.Published);
        // Game C: 1,000,000 VND - 90% = 100,000 VND
        var gameC = await CreateGameAsync(admin, "steep-sale-low", 1_000_000m, 90, GameStatus.Published);

        var max300k = await guest.GetFromJsonAsync<PageResponse<GameSummaryResponse>>($"{PublicGames}?maxPrice=300000");
        Assert.NotNull(max300k);
        Assert.Equal(2, max300k.TotalCount);
        Assert.Contains(max300k.Items, g => g.Id == gameA.Id);
        Assert.Contains(max300k.Items, g => g.Id == gameC.Id);
        Assert.DoesNotContain(max300k.Items, g => g.Id == gameB.Id);

        var range200To300k = await guest.GetFromJsonAsync<PageResponse<GameSummaryResponse>>(
            $"{PublicGames}?minPrice=200000&maxPrice=300000");
        Assert.NotNull(range200To300k);
        Assert.Equal(gameA.Id, Assert.Single(range200To300k.Items).Id);

        var min300k = await guest.GetFromJsonAsync<PageResponse<GameSummaryResponse>>($"{PublicGames}?minPrice=300000");
        Assert.NotNull(min300k);
        Assert.Equal(gameB.Id, Assert.Single(min300k.Items).Id);

        var asc = await guest.GetFromJsonAsync<PageResponse<GameSummaryResponse>>($"{PublicGames}?sort={(int)GameSort.PriceAsc}");
        Assert.NotNull(asc);
        Assert.Equal([gameC.Id, gameA.Id, gameB.Id], asc.Items.Select(i => i.Id).ToArray());

        var desc = await guest.GetFromJsonAsync<PageResponse<GameSummaryResponse>>($"{PublicGames}?sort={(int)GameSort.PriceDesc}");
        Assert.NotNull(desc);
        Assert.Equal([gameB.Id, gameA.Id, gameC.Id], desc.Items.Select(i => i.Id).ToArray());
    }

    [Fact]
    public async Task AdminGamesSummaryCountsReflectFullDatasetAcrossPages()
    {
        using var admin = await SignInAdminAsync();

        await CreateGameAsync(admin, "kpi-pub-paid-1", 200_000m, 0, GameStatus.Published);
        await CreateGameAsync(admin, "kpi-pub-paid-2", 400_000m, 25, GameStatus.Published);
        await CreateGameAsync(admin, "kpi-pub-free-1", 0m, 0, GameStatus.Published);
        await CreateGameAsync(admin, "kpi-draft-paid-1", 150_000m, 0, GameStatus.Draft);
        await CreateGameAsync(admin, "kpi-archived-free-1", 0m, 0, GameStatus.Archived);

        var page1 = await admin.GetFromJsonAsync<PageResponse<GameSummaryResponse>>($"{AdminGames}?pageNumber=1&pageSize=2");
        Assert.NotNull(page1);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(5, page1.TotalCount);
        Assert.NotNull(page1.Summary);
        Assert.Equal(5, page1.Summary.Total);
        Assert.Equal(3, page1.Summary.Published);
        Assert.Equal(2, page1.Summary.Free);
        Assert.Equal(2, page1.Summary.DraftOrArchived);

        var page2 = await admin.GetFromJsonAsync<PageResponse<GameSummaryResponse>>($"{AdminGames}?pageNumber=2&pageSize=2");
        Assert.NotNull(page2);
        Assert.Equal(2, page2.Items.Count);
        Assert.Equal(page1.Summary, page2.Summary);
    }

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> SignInAdminAsync()
    {
        var client = _factory.CreateClient();
        const string password = "CatalogKpi!129";
        var email = $"catalog-kpi-{Guid.NewGuid():N}@example.com";
        using (var scope = _factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, DisplayName = "Catalog KPI Admin", IsActive = true };
            Assert.True((await manager.CreateAsync(user, password)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, SeedConstants.AppRoles.Admin)).Succeeded);
        }

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var credentials = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(credentials);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        return client;
    }

    private static async Task<GameResponse> CreateGameAsync(
        HttpClient admin,
        string slug,
        decimal price,
        int discountPercent,
        GameStatus targetStatus)
    {
        using var createResponse = await admin.PostAsJsonAsync(AdminGames, new SaveGameRequest
        {
            Title = slug,
            Slug = slug,
            Description = "Integration test game",
            Price = price,
            Currency = "VND",
            DiscountPercent = discountPercent,
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<GameResponse>();
        Assert.NotNull(created);

        if (targetStatus != GameStatus.Draft)
        {
            using var statusResponse = await admin.PatchAsJsonAsync(
                $"{AdminGames}/{created.Id}/status",
                new UpdateGameStatusRequest { Status = targetStatus });
            Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
            var updated = await statusResponse.Content.ReadFromJsonAsync<GameResponse>();
            Assert.NotNull(updated);
            return updated;
        }

        return created;
    }
}
