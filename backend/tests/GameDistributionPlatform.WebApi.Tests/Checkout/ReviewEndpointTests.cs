using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Checkout;

public sealed class ReviewEndpointTests : IDisposable
{
    private readonly CustomWebApplicationFactory factory = new ReviewFactory();

    private sealed class ReviewFactory : CustomWebApplicationFactory
    {
        protected override bool IndependentConnections => true;
    }

    [Fact]
    public async Task PublishedGameWithoutReviewsReturnsEmptyJsonAndZeroSummary()
    {
        var url = Route(await AddGameAsync());
        using var guest = factory.CreateClient();
        using var owner = await AccountAsync();
        using var response = await guest.GetAsync(url + "?pageNumber=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var page = (await response.Content.ReadFromJsonAsync<PageResponse<ReviewResponse>>())!;
        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
        Assert.Equal(0, page.TotalPages);
        Assert.Equal(new RatingSummary(0, 0), await guest.GetFromJsonAsync<RatingSummary>(url + "/summary"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(url + "/my")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.GetAsync(url + "/my")).StatusCode);
    }

    [Fact]
    public async Task MissingGameReturnsProblemDetailsThroughRegisteredReviewRoutes()
    {
        using var guest = factory.CreateClient();
        using var owner = await AccountAsync();
        var url = Route(Guid.NewGuid());
        foreach (var (client, suffix) in new[] { (guest, ""), (guest, "/summary"), (owner, "/my") })
        {
            using var response = await client.GetAsync(url + suffix);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(404, problem.GetProperty("status").GetInt32());
            Assert.Equal("Published game was not found.", problem.GetProperty("detail").GetString());
        }
    }

    [Fact]
    public async Task GuestCanReadButOnlyOwnersCanCreateAndAuthorsCanChangeReviews()
    {
        var game = await AddGameAsync();
        var url = Route(game);
        using var guest = factory.CreateClient();
        using var owner = await AccountAsync();
        using var other = await AccountAsync();
        using var inactive = await AccountAsync(false);
        Assert.Equal(new RatingSummary(0, 0), await guest.GetFromJsonAsync<RatingSummary>(url + "/summary"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync(url, new ReviewRequest(5, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await inactive.PostAsJsonAsync(url, new ReviewRequest(5, null))).StatusCode);
        var denied = await other.PostAsJsonAsync(url, new ReviewRequest(5, null));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("review_requires_ownership", (await denied.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        await ClaimAsync(owner, game);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.GetAsync(url + "/my")).StatusCode);
        using var created = await owner.PostAsJsonAsync(url, new { rating = 5, comment = "  <b>Great</b>  ", gameId = Guid.NewGuid(), userId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var review = (await created.Content.ReadFromJsonAsync<ReviewResponse>())!;
        Assert.Equal(game, review.GameId);
        Assert.Equal("<b>Great</b>", review.Comment);
        Assert.True(review.IsMine);
        var publicPage = await guest.GetFromJsonAsync<JsonElement>(url);
        var row = publicPage.GetProperty("items")[0];
        Assert.Equal("Review player", row.GetProperty("displayName").GetString());
        Assert.False(row.GetProperty("isMine").GetBoolean());
        Assert.False(row.TryGetProperty("userId", out _));
        Assert.False(row.TryGetProperty("email", out _));
        Assert.False(row.TryGetProperty("passwordHash", out _));
        Assert.True((await owner.GetFromJsonAsync<ReviewResponse>(url + "/my"))!.IsMine);
        var item = url + "/" + review.Id;
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync(item, new ReviewRequest(3, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync(item)).StatusCode);
        using var updated = await owner.PutAsJsonAsync(item, new ReviewRequest(4, " "));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var revised = (await updated.Content.ReadFromJsonAsync<ReviewResponse>())!;
        Assert.Null(revised.Comment);
        Assert.NotNull(revised.UpdatedAtUtc);
        Assert.Equal(new RatingSummary(4, 1), await guest.GetFromJsonAsync<RatingSummary>(url + "/summary"));
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(item)).StatusCode);
        Assert.Equal(new RatingSummary(0, 0), await guest.GetFromJsonAsync<RatingSummary>(url + "/summary"));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(6, 0)]
    [InlineData(3, 1001)]
    public async Task RejectsInvalidReview(int rating, int commentLength)
    {
        var game = await AddGameAsync();
        using var owner = await AccountAsync();
        await ClaimAsync(owner, game);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await owner.PostAsJsonAsync(Route(game), new ReviewRequest(rating, new string('x', commentLength)))).StatusCode);
    }

    [Fact]
    public async Task ConcurrentCreateKeepsOneReviewAndSummaryAndPaginationAreCorrect()
    {
        var game = await AddGameAsync();
        using var owner = await AccountAsync();
        using var second = await AccountAsync();
        await ClaimAsync(owner, game);
        await ClaimAsync(second, game);
        var url = Route(game);
        var requests = await Task.WhenAll(
            owner.PostAsJsonAsync(url, new ReviewRequest(5, null)),
            owner.PostAsJsonAsync(url, new ReviewRequest(5, null)));
        Assert.Single(requests, item => item.StatusCode == HttpStatusCode.Created);
        var duplicate = Assert.Single(requests, item => item.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("review_already_exists", (await duplicate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Created, (await second.PostAsJsonAsync(url, new ReviewRequest(4, null))).StatusCode);
        Assert.Equal(new RatingSummary(4.5, 2), await owner.GetFromJsonAsync<RatingSummary>(url + "/summary"));
        var first = (await owner.GetFromJsonAsync<PageResponse<ReviewResponse>>(url + "?pageNumber=1&pageSize=1"))!;
        var next = (await owner.GetFromJsonAsync<PageResponse<ReviewResponse>>(url + "?pageNumber=2&pageSize=1"))!;
        Assert.Equal(2, first.TotalPages);
        Assert.Equal(4, Assert.Single(first.Items).Rating);
        Assert.Equal(5, Assert.Single(next.Items).Rating);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync(url + "?pageSize=51")).StatusCode);
    }

    private async Task<Guid> AddGameAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var game = new Game { Title = "Review fixture", Slug = $"review-{Guid.NewGuid():N}", Price = 0, Status = GameStatus.Published };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return game.Id;
    }

    private async Task<HttpClient> AccountAsync(bool active = true)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new ApplicationUser { UserName = $"{Guid.NewGuid():N}@example.test", DisplayName = "Review player", IsActive = active };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", IntegrationTestHelper.CreateTestJwtToken(userId: user.Id));
        return client;
    }

    private static async Task ClaimAsync(HttpClient user, Guid game)
    {
        using var claimed = await user.PostAsJsonAsync("/api/v1/orders", new { gameId = game });
        Assert.Equal(HttpStatusCode.Created, claimed.StatusCode);
    }

    private static string Route(Guid game) => $"/api/v1/games/{game}/reviews";

    public void Dispose() => factory.Dispose();
}
