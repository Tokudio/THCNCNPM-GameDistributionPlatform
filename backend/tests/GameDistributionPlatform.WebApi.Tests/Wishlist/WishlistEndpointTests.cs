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
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Wishlist;

public sealed class WishlistEndpointTests : IDisposable
{
    private const string Wishlist = "/api/v1/wishlist/my";
    private readonly CustomWebApplicationFactory _factory = new();

    [Theory]
    [InlineData("guest")]
    [InlineData("invalid")]
    [InlineData("inactive")]
    public async Task AllRoutesRequireValidJwtForActiveAccount(string scenario)
    {
        using var client = scenario == "inactive" ? await AccountAsync(active: false) : _factory.CreateClient();
        if (scenario == "invalid")
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        }

        var id = Guid.NewGuid();
        using var list = await client.GetAsync(Wishlist);
        using var membership = await client.GetAsync($"{Wishlist}/{id}");
        using var status = await client.GetAsync($"{Wishlist}/status?gameIds={id}");
        using var add = await client.PostAsync($"{Wishlist}/{id}", null);
        using var remove = await client.DeleteAsync($"{Wishlist}/{id}");
        foreach (var response in new[] { list, membership, status, add, remove })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [Theory]
    [InlineData("User")]
    [InlineData("Admin")]
    public async Task CreatesPersonalBookmarkWithFollowableLocationThenReplaysAndDeletes(string role)
    {
        using var client = await AccountAsync(role: role);
        var id = await GameAsync(GameStatus.Published);
        var url = $"{Wishlist}/{id}";
        using var missing = await client.GetAsync(url);
        await AssertProblemAsync(missing, HttpStatusCode.NotFound, "wishlist_item_not_found");

        using var created = await client.PostAsync(url, null);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.True(created.Headers.CacheControl?.NoStore);
        Assert.NotNull(created.Headers.Location);
        Assert.Equal(url, created.Headers.Location.AbsolutePath);
        using var json = await created.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(json);
        Assert.EndsWith("Z", json.RootElement.GetProperty("addedAt").GetString());
        var original = json.RootElement.Deserialize<WishlistMembershipResponse>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.NotNull(original);
        Assert.Equal(id, original.GameId);

        using var replay = await client.PostAsync(url, null);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadFromJsonAsync<WishlistMembershipResponse>());
        using var membership = await client.GetAsync(created.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, membership.StatusCode);
        Assert.True(membership.Headers.CacheControl?.NoStore);
        Assert.Equal(original, await membership.Content.ReadFromJsonAsync<WishlistMembershipResponse>());

        using var remove = await client.DeleteAsync(url);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        using var again = await client.DeleteAsync(url);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        using var after = await client.GetAsync(url);
        await AssertProblemAsync(after, HttpStatusCode.NotFound, "wishlist_item_not_found");
    }

    [Fact]
    public async Task IgnoresUntrustedAccountIdAndScopesListStatusMembershipAndDeletionByJwt()
    {
        var ownerId = Guid.NewGuid();
        using var owner = await AccountAsync(id: ownerId);
        using var admin = await AccountAsync(role: "Admin");
        var id = await GameAsync(GameStatus.Published);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var membership = $"{Wishlist}/{id}";
        using var saved = await owner.PostAsync(membership, null);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);

        using var list = await admin.GetAsync($"{Wishlist}?userId={ownerId}");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.True(list.Headers.CacheControl?.NoStore);
        var page = await list.Content.ReadFromJsonAsync<PageResponse<WishlistItemResponse>>();
        Assert.NotNull(page);
        Assert.Equal(0, page.TotalCount);
        Assert.Empty(page.Items);
        var query = string.Join("&", Enumerable.Repeat($"gameIds={id}", 50));
        using var notSaved = await admin.GetAsync($"{Wishlist}/status?{query}&userId={ownerId}");
        Assert.Equal(HttpStatusCode.OK, notSaved.StatusCode);
        Assert.Empty((await notSaved.Content.ReadFromJsonAsync<WishlistStatusResponse>())!.SavedGameIds);
        using var savedStatus = await owner.GetAsync($"{Wishlist}/status?{query}");
        Assert.Equal(HttpStatusCode.OK, savedStatus.StatusCode);
        Assert.True(savedStatus.Headers.CacheControl?.NoStore);
        Assert.Equal(new[] { id }, (await savedStatus.Content.ReadFromJsonAsync<WishlistStatusResponse>())!.SavedGameIds);

        using var foreign = await admin.GetAsync($"{membership}?userId={ownerId}");
        await AssertProblemAsync(foreign, HttpStatusCode.NotFound, "wishlist_item_not_found");
        using var foreignRemoval = await admin.DeleteAsync($"{membership}?userId={ownerId}");
        Assert.Equal(HttpStatusCode.NoContent, foreignRemoval.StatusCode);
        using var stillSaved = await owner.GetAsync(membership);
        Assert.Equal(HttpStatusCode.OK, stillSaved.StatusCode);
        using var personal = await admin.PostAsJsonAsync($"{membership}?userId={ownerId}", new { userId = ownerId });
        Assert.Equal(HttpStatusCode.Created, personal.StatusCode);
        Assert.Equal(2, await db.UserWishlists.CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(GameStatus.Draft)]
    [InlineData(GameStatus.Archived)]
    public async Task CannotSaveUnavailableGame(GameStatus? status)
    {
        using var client = await AccountAsync();
        var id = status is { } state ? await GameAsync(state) : Guid.NewGuid();
        using var response = await client.PostAsync($"{Wishlist}/{id}", null);
        await AssertProblemAsync(response, HttpStatusCode.NotFound, "wishlist_game_unavailable");
    }

    [Fact]
    public async Task EmptyGuidReturnsProblemDetailsAndMalformedGuidDoesNotMatchRoute()
    {
        using var client = await AccountAsync();
        var empty = $"{Wishlist}/{Guid.Empty}";
        var malformed = $"{Wishlist}/not-a-guid";
        using var getEmpty = await client.GetAsync(empty);
        using var addEmpty = await client.PostAsync(empty, null);
        using var removeEmpty = await client.DeleteAsync(empty);
        using var getMalformed = await client.GetAsync(malformed);
        using var addMalformed = await client.PostAsync(malformed, null);
        using var removeMalformed = await client.DeleteAsync(malformed);
        foreach (var response in new[] { getEmpty, addEmpty, removeEmpty })
        {
            await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        }
        foreach (var response in new[] { getMalformed, addMalformed, removeMalformed })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("?gameIds=")]
    [InlineData("?gameIds=00000000-0000-0000-0000-000000000000")]
    [InlineData("?gameIds=not-a-guid")]
    [InlineData("?gameIds=11111111-1111-1111-1111-111111111111&gameIds=not-a-guid")]
    public async Task InvalidStatusBatchReturnsProblemDetails(string query)
    {
        using var client = await AccountAsync();
        using var response = await client.GetAsync($"{Wishlist}/status{query}");
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RejectsFiftyOneStatusIdsBeforeDeduplication()
    {
        using var client = await AccountAsync();
        var query = string.Join("&", Enumerable.Repeat($"gameIds={Guid.NewGuid()}", 51));
        using var response = await client.GetAsync($"{Wishlist}/status?{query}");
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("pageNumber=0")]
    [InlineData("pageNumber=1000001")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=51")]
    public async Task InvalidPaginationReturnsProblemDetails(string query)
    {
        using var client = await AccountAsync();
        using var response = await client.GetAsync($"{Wishlist}?{query}");
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(GameStatus.Archived)]
    [InlineData(GameStatus.Draft)]
    public async Task ListUsesApprovedJsonShapeAndWithholdsMetadataOnceGameIsHidden(GameStatus hiddenStatus)
    {
        using var client = await AccountAsync();
        var id = await GameAsync(GameStatus.Published);
        using var added = await client.PostAsync($"{Wishlist}/{id}", null);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        using var published = await client.GetFromJsonAsync<JsonDocument>(Wishlist);
        Assert.NotNull(published);
        var item = Assert.Single(published.RootElement.GetProperty("items").EnumerateArray());
        var summary = item.GetProperty("game");
        Assert.Equal(1, published.RootElement.GetProperty("pageNumber").GetInt32());
        Assert.Equal(12, published.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(new[] { "coverImageUrl", "currency", "discountPercent", "price", "title" },
            summary.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("19.95", summary.GetProperty("price").GetString());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Games.SingleAsync(game => game.Id == id)).Status = hiddenStatus;
        await db.SaveChangesAsync();
        using var hidden = await client.GetFromJsonAsync<JsonDocument>(Wishlist);
        Assert.NotNull(hidden);
        var hiddenItem = Assert.Single(hidden.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(new[] { "addedAt", "game", "gameId" },
            hiddenItem.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, hiddenItem.GetProperty("gameId").GetGuid());
        Assert.Equal(item.GetProperty("addedAt").GetString(), hiddenItem.GetProperty("addedAt").GetString());
        Assert.Equal(JsonValueKind.Null, hiddenItem.GetProperty("game").ValueKind);

        var beyond = await client.GetFromJsonAsync<PageResponse<WishlistItemResponse>>($"{Wishlist}?pageNumber=2&pageSize=1");
        Assert.NotNull(beyond);
        Assert.Equal(2, beyond.PageNumber);
        Assert.Equal(1, beyond.PageSize);
        Assert.Equal(1, beyond.TotalCount);
        Assert.Equal(1, beyond.TotalPages);
        Assert.Empty(beyond.Items);
    }

    [Fact]
    public async Task BookmarkAloneDoesNotGrantDownloadOrLibraryOwnership()
    {
        using var client = await AccountAsync();
        var id = await GameAsync(GameStatus.Published);
        using var added = await client.PostAsync($"{Wishlist}/{id}", null);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);

        var library = $"/api/v1/library/my/{id}";
        using var item = await client.GetAsync(library);
        using var info = await client.GetAsync(library + "/download-info");
        using var download = await client.GetAsync(library + "/download");
        foreach (var response in new[] { item, info, download })
        {
            await AssertProblemAsync(response, HttpStatusCode.NotFound, "library_game_not_found");
        }
    }

    [Fact]
    public async Task DevelopmentOpenApiDocumentsFiveBearerSecuredOperations()
    {
        using var factory = new DevelopmentFactory();
        using var client = factory.CreateClient();
        using var document = await client.GetFromJsonAsync<JsonDocument>("/openapi/v1.json");
        Assert.NotNull(document);
        var paths = document.RootElement.GetProperty("paths");
        foreach (var (path, method, success) in new[]
        {
            (Wishlist, "get", "200"), ($"{Wishlist}/status", "get", "200"),
            ($"{Wishlist}/{{gameId}}", "get", "200"), ($"{Wishlist}/{{gameId}}", "post", "201"),
            ($"{Wishlist}/{{gameId}}", "delete", "204")
        })
        {
            var operation = paths.GetProperty(path).GetProperty(method);
            var requirement = Assert.Single(operation.GetProperty("security").EnumerateArray());
            Assert.Empty(requirement.GetProperty("Bearer").EnumerateArray());
            var responses = operation.GetProperty("responses");
            Assert.True(responses.TryGetProperty(success, out _));
            Assert.True(responses.TryGetProperty("401", out _));
        }
        Assert.True(paths.GetProperty($"{Wishlist}/{{gameId}}").GetProperty("post")
            .GetProperty("responses").TryGetProperty("200", out _));
    }

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> AccountAsync(string role = "User", bool active = true, Guid? id = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new ApplicationUser { UserName = $"{Guid.NewGuid():N}@example.test", IsActive = active };
        if (id is { } userId)
        {
            user.Id = userId;
        }
        db.Users.Add(user);
        var roleId = await db.Roles.Where(record => record.Name == role).Select(record => record.Id).SingleAsync();
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = roleId });
        await db.SaveChangesAsync();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", IntegrationTestHelper.CreateTestJwtToken(user.Id));
        return client;
    }

    private async Task<Guid> GameAsync(GameStatus status)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var game = new Game
        {
            Title = "Wishlist fixture", Slug = $"wishlist-fixture-{Guid.NewGuid():N}", Price = 19.95m,
            Status = status, CoverImageUrl = "https://example.test/cover.png", DemoDownloadUrl = "private-fixture.zip"
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return game.Id;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await IntegrationTestHelper.ReadProblemDetailsAsync(response);
        Assert.NotNull(problem);
        Assert.Equal((int)status, problem.Status);
        if (code is not null)
        {
            Assert.Equal(code, Assert.IsType<JsonElement>(problem.Extensions["code"]).GetString());
        }
    }

    private sealed class DevelopmentFactory : CustomWebApplicationFactory
    {
        protected override string TestEnvironment => "Development";
    }
}
