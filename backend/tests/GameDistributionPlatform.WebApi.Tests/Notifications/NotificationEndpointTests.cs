using System.Net;
using System.Net.Http.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.WebApi.Tests.WalletTests;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Notifications;

public sealed class NotificationEndpointTests
{
    private const string Feed = "/api/v1/notifications";

    [Fact]
    public async Task GuestCannotReadOrMutateNotifications()
    {
        using var host = new WalletTestHost();
        using var guest = host.CreateClient();
        using var list = await guest.GetAsync(Feed);
        using var count = await guest.GetAsync(Feed + "/unread-count");
        using var patch = await guest.PatchAsync(Feed + $"/{Guid.NewGuid():D}/read", null);
        using var all = await guest.PostAsync(Feed + "/read-all", null);
        Assert.All(new[] { list, count, patch, all }, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
    }

    [Fact]
    public async Task MockSuccessAndFreeClaimNotifyOnceWhilePendingAndFailedDoNotNotify()
    {
        using var host = new WalletTestHost();
        var owner = await host.CreateAccountAsync();
        using var buyer = host.For(owner);
        var paidGame = await Game(host, "Neon fixture", 59000m);
        var failedGame = await Game(host, "Failed fixture", 39000m);
        var freeGame = await Game(host, "Free fixture", 0m);
        var order = await Create(buyer, paidGame);
        var failed = await Create(buyer, failedGame);
        Assert.Equal(0, (await buyer.GetFromJsonAsync<NotificationUnreadCount>(Feed + "/unread-count"))!.Count);
        using var failure = await Pay(buyer, failed.Id, MockPaymentOutcome.Failure);
        failure.EnsureSuccessStatusCode();
        using (var result = await Pay(buyer, order.Id, MockPaymentOutcome.Success)) result.EnsureSuccessStatusCode();
        using (var replay = await Pay(buyer, order.Id, MockPaymentOutcome.Success)) replay.EnsureSuccessStatusCode();
        var claim = await Create(buyer, freeGame);
        Assert.Equal(OrderStatus.Paid, claim.Status);
        Assert.True(claim.OwnershipGranted);
        using var duplicateClaim = await buyer.PostAsJsonAsync("/api/v1/orders", new { gameId = freeGame });
        Assert.Equal(HttpStatusCode.Conflict, duplicateClaim.StatusCode);

        using var response = await buyer.GetAsync(Feed);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var items = (await response.Content.ReadFromJsonAsync<NotificationPage>())!.Items;
        Assert.Equal(2, items.Count);
        Assert.Contains(items, row => row.Type == NotificationType.MockPurchase && row.TargetUrl == $"/library/{paidGame:D}" &&
            row.Message.Contains("Neon fixture", StringComparison.Ordinal));
        Assert.Contains(items, row => row.Type == NotificationType.FreeClaim && row.TargetUrl == $"/library/{freeGame:D}");
        await host.WithDb(async db =>
        {
            Assert.Equal(2, await db.UserLibraries.CountAsync(row => row.UserId == owner));
            Assert.Equal(2, await db.Notifications.CountAsync(row => row.UserId == owner));
        });
    }

    [Fact]
    public async Task ReadOperationsAreScopedAndIdempotent()
    {
        using var host = new WalletTestHost();
        var ownerId = await host.CreateAccountAsync();
        var otherId = await host.CreateAccountAsync();
        using var owner = host.For(ownerId);
        using var other = host.For(otherId);
        var first = await Seed(host, ownerId, DateTime.UtcNow);
        await Seed(host, ownerId, DateTime.UtcNow.AddMinutes(-5));
        var otherNote = await Seed(host, otherId, DateTime.UtcNow);
        var before = (await owner.GetFromJsonAsync<NotificationPage>(Feed))!.Items;
        Assert.Equal(2, before.Count);
        Assert.DoesNotContain(before, row => row.Id == otherNote.Id);

        using var denied = await other.PatchAsync($"{Feed}/{first.Id:D}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var marked = await owner.PatchAsync($"{Feed}/{first.Id:D}/read", null);
        marked.EnsureSuccessStatusCode();
        var original = (await marked.Content.ReadFromJsonAsync<NotificationResponse>())!;
        Assert.True(original.IsRead);
        Assert.NotNull(original.ReadAtUtc);
        using var replay = await owner.PatchAsync($"{Feed}/{first.Id:D}/read", null);
        Assert.Equal(original, await replay.Content.ReadFromJsonAsync<NotificationResponse>());
        Assert.Equal(1, (await owner.GetFromJsonAsync<NotificationUnreadCount>(Feed + "/unread-count"))!.Count);

        using var markedAll = await owner.PostAsync(Feed + "/read-all", null);
        Assert.Equal(HttpStatusCode.NoContent, markedAll.StatusCode);
        using var repeat = await owner.PostAsync(Feed + "/read-all", null);
        Assert.Equal(HttpStatusCode.NoContent, repeat.StatusCode);
        Assert.Equal(0, (await owner.GetFromJsonAsync<NotificationUnreadCount>(Feed + "/unread-count"))!.Count);
        Assert.Equal(1, (await other.GetFromJsonAsync<NotificationUnreadCount>(Feed + "/unread-count"))!.Count);
        Assert.All((await owner.GetFromJsonAsync<NotificationPage>(Feed))!.Items, item => Assert.True(item.IsRead));
    }

    [Fact]
    public async Task CursorPaginatesSameTimestampWithoutRepeatingRows()
    {
        using var host = new WalletTestHost();
        var userId = await host.CreateAccountAsync();
        using var user = host.For(userId);
        var timestamp = DateTime.UtcNow;
        var older = await Seed(host, userId, timestamp.AddMinutes(-1));
        var one = await Seed(host, userId, timestamp);
        var two = await Seed(host, userId, timestamp);
        var first = (await user.GetFromJsonAsync<NotificationPage>(Feed + "?limit=1"))!;
        Assert.NotNull(first.NextCursor);
        var next = (await user.GetFromJsonAsync<NotificationPage>(Feed + $"?limit=2&cursor={first.NextCursor}"))!;
        Assert.Null(next.NextCursor);
        Assert.Equal(older.Id, next.Items[^1].Id);
        Assert.Equal(new[] { one.Id, two.Id, older.Id }.Order(), first.Items.Concat(next.Items).Select(row => row.Id).Order());
        using var invalid = await user.GetAsync(Feed + "?cursor=invalid");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var limit = await user.GetAsync(Feed + "?limit=51");
        Assert.Equal(HttpStatusCode.BadRequest, limit.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NotificationWriteFailureRollsBackOrderPaymentAndOwnership(bool free)
    {
        using var host = new WalletTestHost();
        var owner = await host.CreateAccountAsync();
        using var buyer = host.For(owner);
        var game = await Game(host, "Rollback fixture", free ? 0m : 39000m);
        var pending = free ? null : await Create(buyer, game);
        host.WriteFault.Table = "Notifications";
        using var failure = free
            ? await buyer.PostAsJsonAsync("/api/v1/orders", new { gameId = game })
            : await Pay(buyer, pending!.Id, MockPaymentOutcome.Success);
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        Assert.Null(host.WriteFault.Table);
        await host.WithDb(async db =>
        {
            Assert.Empty(await db.Notifications.ToListAsync());
            Assert.Empty(await db.Payments.ToListAsync());
            Assert.Empty(await db.UserLibraries.ToListAsync());
            if (free) Assert.Empty(await db.Orders.ToListAsync());
            else Assert.Equal(OrderStatus.Pending, (await db.Orders.SingleAsync()).Status);
        });
    }

    [Fact]
    public async Task EventKeyConstraintRejectsDuplicateEventForTheSameUser()
    {
        using var host = new WalletTestHost();
        var user = await host.CreateAccountAsync();
        var order = Guid.NewGuid();
        await host.WithDb(async db =>
        {
            db.Notifications.Add(new Notification(user, order, Guid.NewGuid(), "Fixture", NotificationType.FreeClaim, DateTime.UtcNow));
            await db.SaveChangesAsync();
            db.Notifications.Add(new Notification(user, order, Guid.NewGuid(), "Fixture", NotificationType.FreeClaim, DateTime.UtcNow));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });
        await host.WithDb(async db => Assert.Single(await db.Notifications.ToListAsync()));
    }

    private static async Task<Guid> Game(WalletTestHost host, string title, decimal price)
    {
        var game = new Game { Title = title, Slug = $"fixture-{Guid.NewGuid():N}", Description = "Notification fixture",
            Status = GameStatus.Published, Price = price };
        await host.WithDb(async db => { db.Games.Add(game); await db.SaveChangesAsync(); });
        return game.Id;
    }

    private static async Task<Notification> Seed(WalletTestHost host, Guid user, DateTime timestamp)
    {
        var note = new Notification(user, Guid.NewGuid(), Guid.NewGuid(), "Fixture", NotificationType.FreeClaim, timestamp);
        await host.WithDb(async db => { db.Notifications.Add(note); await db.SaveChangesAsync(); });
        return note;
    }

    private static async Task<OrderResponse> Create(HttpClient client, Guid gameId)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/orders", new { gameId });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    private static Task<HttpResponseMessage> Pay(HttpClient client, Guid id, MockPaymentOutcome outcome) =>
        client.PostAsJsonAsync($"/api/v1/orders/{id:D}/mock-payment", new { outcome });
}
