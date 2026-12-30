using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.WalletTests;

public sealed class WalletEndpointTests
{
    private const string My = "/api/v1/wallet/my";
    private const string Admin = "/api/v1/admin/wallet";
    private static readonly object Approve = new { decision = "approve" };

    [Fact]
    public async Task DisabledWalletFailsClosedAndGuestStillGetsAuthenticationChallenge()
    {
        using var host = new WalletTestHost(enabled: false);
        using var guest = host.CreateClient();
        using var guestResult = await guest.GetAsync(My);
        await Problem(guestResult, HttpStatusCode.Unauthorized);

        using var user = host.For(await host.CreateAccountAsync());
        using var read = await user.GetAsync(My);
        await Problem(read, HttpStatusCode.NotFound, "wallet_unavailable");
        using var write = await Post(user, My + "/topups", Topup(), Key());
        await Problem(write, HttpStatusCode.NotFound, "wallet_unavailable");
        await host.WithDb(async db => Assert.Empty(await db.Wallets.ToListAsync()));
    }

    [Fact]
    public async Task EnabledGuardRejectsUnsupportedProvider()
    {
        using var host = new WalletTestHost(useFakeGuard: false);
        using var user = host.For(await host.CreateAccountAsync());
        using var result = await user.GetAsync(My);
        await Problem(result, HttpStatusCode.ServiceUnavailable, "wallet_not_ready");
    }

    [Fact]
    public async Task EmptyWalletIsReadOnlyAndTopupCreationIsScoped()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var other = host.For(await host.CreateAccountAsync());
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        using var empty = await user.GetAsync(My);
        Assert.True(empty.Headers.CacheControl?.NoStore);
        var summary = (await empty.Content.ReadFromJsonAsync<WalletSummary>())!;
        Assert.False(summary.Exists);
        Assert.Equal("0.00", summary.Balance);
        await host.WithDb(async db => Assert.Empty(await db.Wallets.ToListAsync()));

        var key = Key();
        var topup = await Create(user, key);
        Assert.Equal(WalletTopupStatus.Pending, topup.Status);
        Assert.Equal("10000.00", topup.Amount);
        using var outside = await other.GetAsync($"{My}/topups/{topup.Id}");
        await Problem(outside, HttpStatusCode.NotFound, "wallet_topup_not_found");
        using var outsideReceipt = await GetWithKey(other, My + "/operations/create-topup", key);
        await Problem(outsideReceipt, HttpStatusCode.NotFound, "wallet_operation_not_found");
        using var userAdmin = await Post(user, $"{Admin}/topups/{topup.Id}/review", Approve, Key());
        await Problem(userAdmin, HttpStatusCode.Forbidden);
        var detail = await admin.GetFromJsonAsync<AdminWalletTopupResponse>($"{Admin}/topups/{topup.Id}");
        Assert.Equal(topup.Id, detail?.Topup.Id);
        Assert.True(detail?.CanReview);
        Assert.False(detail?.AllowSelfReview);
        await AssertState(host, 1, 1, 1, 0, 0m);
    }

    [Fact]
    public async Task LocalDevSelfReviewFlag_AllowsAdminSelfReviewAndCreditsWalletOnlyWhenEnabled()
    {
        // Default (flag false): Admin self-review is blocked with 403 wallet_self_review and CanReview = false.
        using (var strictHost = new WalletTestHost(allowSelfReviewInLocalDev: false))
        {
            var adminId = await strictHost.CreateAccountAsync("Admin");
            using var adminClient = strictHost.For(adminId);
            var ownTopup = await Create(adminClient, Key());

            var detail = await adminClient.GetFromJsonAsync<AdminWalletTopupResponse>($"{Admin}/topups/{ownTopup.Id}");
            Assert.NotNull(detail);
            Assert.False(detail!.CanReview);
            Assert.False(detail.AllowSelfReview);

            using var denied = await Post(adminClient, $"{Admin}/topups/{ownTopup.Id}/review", Approve, Key());
            await Problem(denied, HttpStatusCode.Forbidden, "wallet_self_review");
        }

        // Local Dev (flag true): Admin receives CanReview = true and can approve their own top-up.
        using (var localHost = new WalletTestHost(allowSelfReviewInLocalDev: true))
        {
            var adminId = await localHost.CreateAccountAsync("Admin");
            using var adminClient = localHost.For(adminId);
            var ownTopup = await Create(adminClient, Key());

            var detail = await adminClient.GetFromJsonAsync<AdminWalletTopupResponse>($"{Admin}/topups/{ownTopup.Id}");
            Assert.NotNull(detail);
            Assert.True(detail!.CanReview);
            Assert.True(detail.AllowSelfReview);

            using var approved = await Post(adminClient, $"{Admin}/topups/{ownTopup.Id}/review", Approve, Key());
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

            var summary = await adminClient.GetFromJsonAsync<WalletSummary>(My);
            Assert.Equal("10000.00", summary?.Balance);
        }
    }

    [Theory]
    [InlineData("-10000", "VND", "wallet_invalid_amount")]
    [InlineData("0", "VND", "wallet_invalid_amount")]
    [InlineData("10000.50", "VND", "wallet_invalid_amount")]
    [InlineData("10000", "USD", "wallet_currency_unsupported")]
    [InlineData("9999", "VND", "wallet_topup_limits")]
    [InlineData("5000001", "VND", "wallet_topup_limits")]
    public async Task InvalidTopupLeavesNoSideEffects(string amount, string currency, string code)
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var response = await Post(user, My + "/topups", new { amount, currency }, Key());
        await Problem(response, HttpStatusCode.BadRequest, code);
        await AssertState(host, 0, 0, 0, 0, 0m);
    }

    [Fact]
    public async Task RejectsClientAuthorityMalformedIdAndInvalidKey()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var missing = await Post(user, My + "/topups", Topup());
        await Problem(missing, HttpStatusCode.BadRequest, "wallet_invalid_idempotency_key");
        using var invalid = await Post(user, My + "/topups", Topup(), "bad-key");
        await Problem(invalid, HttpStatusCode.BadRequest, "wallet_invalid_idempotency_key");
        using var tampered = await Post(user, My + "/topups",
            new { amount = "10000", currency = "VND", status = "Approved", balance = 100000 }, Key());
        await Problem(tampered, HttpStatusCode.BadRequest);
        using var wrongNumber = await Post(user, My + "/topups", new { amount = 10000, currency = "VND" }, Key());
        await Problem(wrongNumber, HttpStatusCode.BadRequest);
        using var emptyId = await user.GetAsync($"{My}/topups/{Guid.Empty}");
        await Problem(emptyId, HttpStatusCode.BadRequest, "wallet_invalid_topup_id");
        using var badRouteId = await user.GetAsync($"{My}/topups/not-a-guid");
        Assert.Equal(HttpStatusCode.NotFound, badRouteId.StatusCode);
        await AssertState(host, 0, 0, 0, 0, 0m);
    }

    [Fact]
    public async Task ConcurrentCreateAndReviewsConvergeOnOneWalletAndOneDecisionInSqlite()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var adminOne = host.For(await host.CreateAccountAsync("Admin"));
        using var adminTwo = host.For(await host.CreateAccountAsync("Admin"));
        var key = Key();
        var created = await Task.WhenAll(Create(user, key), Create(user, key));
        Assert.Equal(created[0], created[1]);

        var path = $"{Admin}/topups/{created[0].Id}/review";
        var responses = await Task.WhenAll(
            Post(adminOne, path, Approve, Key()),
            Post(adminTwo, path, new { decision = "reject", rejectionReason = "Fixture" }, Key()));
        using var approval = responses[0];
        using var rejection = responses[1];
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict },
            responses.Select(response => response.StatusCode).Order().ToArray());
        await AssertState(host, 1, 1, 2, approval.IsSuccessStatusCode ? 1 : 0,
            approval.IsSuccessStatusCode ? 10000m : 0m);
    }

    [Fact]
    public async Task ReplayKeepsOriginalResponsesAndApprovePostsOneCredit()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        using var anotherAdmin = host.For(await host.CreateAccountAsync("Admin"));
        var createKey = Key();
        var reviewKey = Key();
        var requested = await Create(user, createKey);
        var review = await Review(admin, requested.Id, Approve, reviewKey);
        Assert.Equal(WalletTopupStatus.Approved, review.Topup.Status);
        Assert.Equal(review, await Review(admin, requested.Id, Approve, reviewKey));
        Assert.Equal(requested, await Create(user, createKey, "00010000"));

        var current = await user.GetFromJsonAsync<WalletTopupResponse>($"{My}/topups/{requested.Id}");
        Assert.Equal(WalletTopupStatus.Approved, current?.Status);
        using var duplicate = await Post(anotherAdmin, $"{Admin}/topups/{requested.Id}/review", Approve, Key());
        await Problem(duplicate, HttpStatusCode.Conflict, "wallet_topup_reviewed");
        using var mismatch = await Post(admin, $"{Admin}/topups/{requested.Id}/review",
            new { decision = "reject", rejectionReason = "Changed" }, reviewKey);
        await Problem(mismatch, HttpStatusCode.Conflict, "idempotency_key_reused");
        using var createMismatch = await Post(user, My + "/topups", Topup("20000"), createKey);
        await Problem(createMismatch, HttpStatusCode.Conflict, "idempotency_key_reused");

        using var receipt = await GetWithKey(admin, Admin + "/operations/review-topup", reviewKey);
        Assert.Equal(review, await receipt.Content.ReadFromJsonAsync<WalletOperationReceipt>());
        var history = await user.GetFromJsonAsync<WalletPage<WalletTransactionResponse>>(My + "/transactions");
        var credit = Assert.Single(history!.Items);
        Assert.Equal("1", credit.Sequence);
        Assert.Equal("0.00", credit.BalanceBefore);
        Assert.Equal("10000.00", credit.BalanceAfter);
        Assert.Equal(requested.Id, credit.TopupRequestId);
        await AssertState(host, 1, 1, 2, 1, 10000m);
    }

    [Fact]
    public async Task RejectionDoesNotCreditAndCannotBeReopened()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        var topup = await Create(user);
        using var invalid = await Post(admin, $"{Admin}/topups/{topup.Id}/review", new { decision = "reject" }, Key());
        await Problem(invalid, HttpStatusCode.BadRequest, "wallet_invalid_review");
        var reviewed = await Review(admin, topup.Id, new { decision = "reject", rejectionReason = "  Fixture  " }, Key());
        Assert.Equal(WalletTopupStatus.Rejected, reviewed.Topup.Status);
        Assert.Equal("Fixture", reviewed.Topup.RejectionReason);
        using var approve = await Post(admin, $"{Admin}/topups/{topup.Id}/review", Approve, Key());
        await Problem(approve, HttpStatusCode.Conflict, "wallet_topup_reviewed");
        await AssertState(host, 1, 1, 2, 0, 0m);
    }

    [Fact]
    public async Task SelfReviewRevokedAdminAndInactiveAccountsAreDenied()
    {
        using var host = new WalletTestHost();
        var adminId = await host.CreateAccountAsync("Admin");
        using var admin = host.For(adminId);
        var request = await Create(admin);
        using var own = await Post(admin, $"{Admin}/topups/{request.Id}/review", Approve, Key());
        await Problem(own, HttpStatusCode.Forbidden, "wallet_self_review");

        await host.WithDb(async db =>
        {
            db.UserRoles.Remove(await db.UserRoles.SingleAsync(row => row.UserId == adminId));
            await db.SaveChangesAsync();
        });
        using var revoked = await Post(admin, $"{Admin}/topups/{request.Id}/review", Approve, Key());
        await Problem(revoked, HttpStatusCode.Forbidden);
        using var inactive = host.For(await host.CreateAccountAsync(active: false));
        using var inactiveRead = await inactive.GetAsync(My);
        await Problem(inactiveRead, HttpStatusCode.Unauthorized);
        await AssertState(host, 1, 1, 1, 0, 0m);
    }

    [Fact]
    public async Task FrozenWalletRemainsReadableAndRejectsAllWrites()
    {
        using var host = new WalletTestHost();
        var ownerId = await host.CreateAccountAsync();
        using var user = host.For(ownerId);
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        var topup = await Create(user);
        await host.WithDb(async db => await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "Wallets" SET "Status" = {(int)WalletStatus.Frozen} WHERE "UserId" = {ownerId}"""));
        var wallet = await user.GetFromJsonAsync<WalletSummary>(My);
        Assert.Equal(WalletStatus.Frozen, wallet?.Status);
        using var create = await Post(user, My + "/topups", Topup(), Key());
        await Problem(create, HttpStatusCode.Conflict, "wallet_frozen");
        using var review = await Post(admin, $"{Admin}/topups/{topup.Id}/review", Approve, Key());
        await Problem(review, HttpStatusCode.Conflict, "wallet_frozen");
        await AssertState(host, 1, 1, 1, 0, 0m);
    }

    [Fact]
    public async Task CreditLimitAndCursorWorkWithEqualTimestamps()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        var first = await Create(user, amount: "5000000");
        var second = await Create(user, amount: "5000000");
        var third = await Create(user, amount: "10000");
        await Review(admin, first.Id, Approve, Key());
        await Review(admin, second.Id, Approve, Key());
        using var capped = await Post(admin, $"{Admin}/topups/{third.Id}/review", Approve, Key());
        await Problem(capped, HttpStatusCode.Conflict, "wallet_daily_credit_limit");

        var list = await user.GetFromJsonAsync<WalletPage<WalletTopupResponse>>(My + "/topups?limit=1");
        Assert.NotNull(list!.NextCursor);
        var next = await user.GetFromJsonAsync<WalletPage<WalletTopupResponse>>(
            $"{My}/topups?limit=2&cursor={list.NextCursor}");
        Assert.Null(next!.NextCursor);
        Assert.Equal(3, list.Items.Concat(next.Items).Select(item => item.Id).Distinct().Count());

        var ledger = await user.GetFromJsonAsync<WalletPage<WalletTransactionResponse>>(My + "/transactions?limit=1");
        Assert.Equal("2", Assert.Single(ledger!.Items).Sequence);
        var previous = await user.GetFromJsonAsync<WalletPage<WalletTransactionResponse>>(
            $"{My}/transactions?limit=1&cursor={ledger.NextCursor}");
        Assert.Equal("1", Assert.Single(previous!.Items).Sequence);
        using var invalidCursor = await user.GetAsync(My + "/transactions?cursor=abc");
        await Problem(invalidCursor, HttpStatusCode.BadRequest, "wallet_invalid_cursor");
        await AssertState(host, 1, 3, 5, 2, 10000000m);

        host.Clock.Now = host.Clock.Now.AddHours(24);
        await Review(admin, third.Id, Approve, Key());
        await AssertState(host, 1, 3, 6, 3, 10010000m);
    }

    [Fact]
    public async Task CreateRollsBackNewWalletAndRequestIfReceiptInsertFails()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        var key = Key();
        host.WriteFault.Table = "WalletOperations";
        using var failed = await Post(user, My + "/topups", Topup(), key);
        await Problem(failed, HttpStatusCode.InternalServerError);
        await AssertState(host, 0, 0, 0, 0, 0m);
        await Create(user, key);
        await AssertState(host, 1, 1, 1, 0, 0m);
    }

    [Theory]
    [InlineData("WalletTransactions")]
    [InlineData("WalletOperations")]
    public async Task ApproveRollsBackCreditDecisionAndReceiptOnWriteFailure(string table)
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        var topup = await Create(user);
        var key = Key();
        host.WriteFault.Table = table;
        using var failed = await Post(admin, $"{Admin}/topups/{topup.Id}/review", Approve, key);
        await Problem(failed, HttpStatusCode.InternalServerError);
        await AssertState(host, 1, 1, 1, 0, 0m);
        var pending = await user.GetFromJsonAsync<WalletTopupResponse>($"{My}/topups/{topup.Id}");
        Assert.Equal(WalletTopupStatus.Pending, pending?.Status);
        await Review(admin, topup.Id, Approve, key);
        await AssertState(host, 1, 1, 2, 1, 10000m);
    }

    [Fact]
    public async Task LostCommitAcknowledgementReturnsDurableReceiptWithoutReexecuting()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        var topup = await Create(user);
        var key = Key();
        host.CommitFault.LoseAcknowledgement = true;
        var receipt = await Review(admin, topup.Id, Approve, key);
        Assert.NotNull(host.CommitFault.InterruptedContext);
        Assert.Throws<ObjectDisposedException>(() => host.CommitFault.InterruptedContext!.ChangeTracker);
        Assert.Equal(receipt, await Review(admin, topup.Id, Approve, key));
        await AssertState(host, 1, 1, 2, 1, 10000m);
    }

    [Fact]
    public async Task InterruptedCommitWithNoReceiptFailsClosedAndCallerCanUseSameKey()
    {
        using var host = new WalletTestHost();
        using var user = host.For(await host.CreateAccountAsync());
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        var topup = await Create(user);
        var key = Key();
        host.CommitFault.CancelBeforeCommit = true;
        using var unavailable = await Post(admin, $"{Admin}/topups/{topup.Id}/review", Approve, key);
        await Problem(unavailable, HttpStatusCode.ServiceUnavailable, "operation_outcome_unknown");
        await AssertState(host, 1, 1, 1, 0, 0m);
        Assert.Throws<ObjectDisposedException>(() => host.CommitFault.InterruptedContext!.ChangeTracker);
        await Review(admin, topup.Id, Approve, key);
        await AssertState(host, 1, 1, 2, 1, 10000m);
    }

    [Fact]
    public async Task CreatingWalletTopupNotifiesActiveAdminsWithAmountAndLinkWithoutNotifyingRequesterOrDuplicatingOnReplay()
    {
        using var host = new WalletTestHost();
        var userId = await host.CreateAccountAsync("User");
        var admin1Id = await host.CreateAccountAsync("Admin");
        var admin2Id = await host.CreateAccountAsync("Admin");
        var inactiveAdminId = await host.CreateAccountAsync("Admin", active: false);
        await host.WithDb(async db =>
        {
            var requester = await db.Users.SingleAsync(u => u.Id == userId);
            requester.DisplayName = "Nguyễn Văn A";
            await db.SaveChangesAsync();
        });

        using var user = host.For(userId);
        using var admin1 = host.For(admin1Id);
        using var admin2 = host.For(admin2Id);

        var key = Key();
        var topup = await Create(user, key, amount: "200000");

        // Idempotent replay with the same key must NOT create duplicate notifications.
        using (var replay = await Post(user, My + "/topups", Topup("200000"), key))
        {
            Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        }

        // Requesting user receives 0 notifications.
        var userCount = await user.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count");
        Assert.Equal(0, userCount!.Count);

        // Each active Admin receives exactly 1 notification with amount and navigation link.
        foreach (var adminClient in new[] { admin1, admin2 })
        {
            var unread = await adminClient.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count");
            Assert.Equal(1, unread!.Count);
            var page = await adminClient.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
            var note = Assert.Single(page!.Items);
            Assert.Equal(NotificationType.AdminWalletTopupRequest, note.Type);
            Assert.False(note.IsRead);
            Assert.Contains("Nguyễn Văn A", note.Message);
            Assert.Contains("200.000 ₫", note.Message);
            Assert.Equal($"/admin/wallet/topups/{topup.Id:D}", note.TargetUrl);
        }

        // Inactive Admin receives 0 notifications.
        await host.WithDb(async db =>
            Assert.Equal(0, await db.Notifications.CountAsync(n => n.UserId == inactiveAdminId)));
    }

    private static async Task AssertState(WalletTestHost host, int wallets, int topups, int receipts, int ledger, decimal balance)
    {
        await host.WithDb(async db =>
        {
            Assert.Equal(wallets, await db.Wallets.CountAsync());
            Assert.Equal(topups, await db.WalletTopupRequests.CountAsync());
            Assert.Equal(receipts, await db.WalletOperations.CountAsync());
            Assert.Equal(ledger, await db.WalletTransactions.CountAsync());
            if (wallets == 1)
            {
                var wallet = await db.Wallets.SingleAsync();
                Assert.Equal(balance, wallet.Balance);
                Assert.Equal(ledger, wallet.LastSequence);
            }
        });
    }

    private static async Task<WalletTopupResponse> Create(HttpClient client, string? key = null, string amount = "10000")
    {
        using var response = await Post(client, My + "/topups", Topup(amount), key ?? Key());
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = (await response.Content.ReadFromJsonAsync<WalletTopupResponse>())!;
        Assert.EndsWith($"/topups/{body.Id}", response.Headers.Location?.ToString());
        return body;
    }

    private static async Task<WalletOperationReceipt> Review(HttpClient client, Guid id, object body, string key)
    {
        using var response = await Post(client, $"{Admin}/topups/{id}/review", body, key);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<WalletOperationReceipt>())!;
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string url, object body, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> GetWithKey(HttpClient client, string url, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static async Task Problem(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {status}, received {response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        if (code is not null)
        {
            using var json = JsonDocument.Parse(body);
            Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        }
    }

    private static string Key() => Guid.NewGuid().ToString("D");
    private static object Topup(string amount = "10000") => new { amount, currency = "VND" };
}
