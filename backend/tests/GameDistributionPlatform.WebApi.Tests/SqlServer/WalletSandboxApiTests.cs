using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

[Collection(WalletSandboxApiCollection.Name)]
[Trait("Database", "SqlServer")]
public sealed class WalletSandboxApiTests(WalletSandboxApiFixture fixture)
{
    private const string My = "/api/v1/wallet/my";
    private const string Admin = "/api/v1/admin/wallet";
    private const string CreateReceipt = My + "/operations/create-topup";
    private const string ReviewReceipt = Admin + "/operations/review-topup";
    private static object Approve => new { decision = "approve" };
    private static object Reject => new { decision = "reject", rejectionReason = "Sandbox verification" };
    private CancellationToken Token => fixture.Token;

    [WalletSandboxApiFact]
    public async Task SandboxHttpFlowReconcilesSummaryApprovalRejectionAndCursorHistory()
    {
        var owner = await fixture.Account();
        var approver = await fixture.Account(admin: true);
        var visitor = await fixture.Account();
        using var user = fixture.Client(owner);
        using var admin = fixture.Client(approver, admin: true);
        using var another = fixture.Client(visitor);

        using (var response = await Send(user, HttpMethod.Get, My))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
            Assert.False(json.RootElement.GetProperty("exists").GetBoolean());
            Assert.Equal(JsonValueKind.String, json.RootElement.GetProperty("balance").ValueKind);
            Assert.Equal("0.00", json.RootElement.GetProperty("balance").GetString());
        }
        Assert.False(await fixture.Read(db => db.Wallets.AnyAsync(w => w.UserId == owner, Token)));

        var createKey = Guid.NewGuid();
        var first = await Create(user, createKey, "10000");
        Assert.Equal(WalletTopupStatus.Pending, first.Status);
        Assert.Equal("0.00", (await Get<WalletSummary>(user, My)).Balance);
        var createReceipt = await Get<WalletOperationReceipt>(user, CreateReceipt, createKey);
        Assert.Equal(201, createReceipt.HttpStatus);
        Assert.Equal(first.Id, createReceipt.Topup.Id);
        Assert.Equal("topup_created", createReceipt.OutcomeCode);
        var listedPending = await Get<WalletPage<WalletTopupResponse>>(user, My + "/topups?status=Pending");
        Assert.Equal(first.Id, Assert.Single(listedPending.Items).Id);

        var reviewKey = Guid.NewGuid();
        var review = await Review(admin, first.Id, reviewKey, Approve);
        Assert.Equal(WalletTopupStatus.Approved, review.Topup.Status);
        Assert.Equal("topup_approved", review.OutcomeCode);
        Assert.Equal(review, await Get<WalletOperationReceipt>(admin, ReviewReceipt, reviewKey));
        Assert.Equal("10000.00", (await Get<WalletSummary>(user, My)).Balance);

        var second = await Create(user, Guid.NewGuid(), "25000");
        await Review(admin, second.Id, Guid.NewGuid(), Approve);
        var rejected = await Create(user, Guid.NewGuid(), "15000");
        var rejection = await Review(admin, rejected.Id, Guid.NewGuid(), Reject);
        Assert.Equal(WalletTopupStatus.Rejected, rejection.Topup.Status);
        Assert.Equal("Sandbox verification", rejection.Topup.RejectionReason);

        var page = await Get<WalletPage<WalletTransactionResponse>>(user, My + "/transactions?limit=1");
        var latest = Assert.Single(page.Items);
        Assert.Equal("2", latest.Sequence);
        Assert.Equal("2", page.NextCursor);
        Assert.Equal(second.Id, latest.TopupRequestId);
        Assert.Equal("25000.00", latest.Amount);
        Assert.Equal("10000.00", latest.BalanceBefore);
        Assert.Equal("35000.00", latest.BalanceAfter);
        Assert.Equal(WalletTransactionType.TopupCredit, latest.Type);
        var next = await Get<WalletPage<WalletTransactionResponse>>(user, My + "/transactions?limit=1&cursor=" + page.NextCursor);
        Assert.Equal("1", Assert.Single(next.Items).Sequence);
        Assert.Equal(first.Id, Assert.Single(next.Items).TopupRequestId);
        Assert.Null(next.NextCursor);

        var topupPage = await Get<WalletPage<WalletTopupResponse>>(user, My + "/topups?status=Approved&limit=1");
        Assert.Equal(second.Id, Assert.Single(topupPage.Items).Id);
        Assert.NotNull(topupPage.NextCursor);
        var topupNext = await Get<WalletPage<WalletTopupResponse>>(user,
            My + "/topups?status=Approved&limit=1&cursor=" + Uri.EscapeDataString(topupPage.NextCursor));
        Assert.Equal(first.Id, Assert.Single(topupNext.Items).Id);
        Assert.Null(topupNext.NextCursor);
        var userDetail = await Get<WalletTopupResponse>(user, $"{My}/topups/{first.Id:D}");
        Assert.Equal(WalletTopupStatus.Approved, userDetail.Status);
        Assert.NotNull(userDetail.ReviewedAtUtc);
        using (var response = await Send(user, HttpMethod.Get, $"{My}/topups/{first.Id:D}"))
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
            Assert.False(json.RootElement.TryGetProperty("reviewedByUserId", out _));
        }
        var adminDetail = await Get<AdminWalletTopupResponse>(admin, $"{Admin}/topups/{first.Id:D}");
        Assert.Equal(owner, adminDetail.UserId);
        Assert.Equal(approver, adminDetail.ReviewedByUserId);
        var adminList = await Get<WalletPage<AdminWalletTopupResponse>>(admin, Admin + "/topups?status=Rejected&limit=50");
        Assert.Contains(adminList.Items, entry => entry.Topup.Id == rejected.Id && entry.UserId == owner);

        Assert.Equal(first, await Create(user, createKey, "10000"));
        Assert.Equal(review, await Review(admin, first.Id, reviewKey, Approve));
        Assert.Equal(createReceipt, await Get<WalletOperationReceipt>(user, CreateReceipt, createKey));
        Assert.Equal("35000.00", (await Get<WalletSummary>(user, My)).Balance);
        Assert.False((await Get<WalletSummary>(another, My)).Exists);
        Assert.Empty((await Get<WalletPage<WalletTransactionResponse>>(another, My + "/transactions")).Items);
        Assert.Empty((await Get<WalletPage<WalletTopupResponse>>(another, My + "/topups")).Items);
        await Expect(await Send(another, HttpMethod.Get, $"{My}/topups/{first.Id:D}"), HttpStatusCode.NotFound, "wallet_topup_not_found");
        await Expect(await Send(another, HttpMethod.Get, CreateReceipt, key: createKey.ToString("D")), HttpStatusCode.NotFound, "wallet_operation_not_found");

        user.DefaultRequestHeaders.Authorization = null;
        await Expect(await Send(user, HttpMethod.Get, My), HttpStatusCode.Unauthorized);
        user.DefaultRequestHeaders.Authorization = new("Bearer", "invalid-test-session");
        await Expect(await Send(user, HttpMethod.Get, My), HttpStatusCode.Unauthorized);
        await AssertWallet(owner, balance: 35_000, topups: 3, ledger: 2);
    }

    [WalletSandboxApiFact]
    public async Task SecurityNegativesRejectUnauthorizedInvalidFrozenAndTerminalWrites()
    {
        var userId = await fixture.Account();
        var adminId = await fixture.Account(admin: true);
        var revokedId = await fixture.Account(admin: true);
        var inactiveId = await fixture.Account(active: false);
        using var user = fixture.Client(userId, admin: true); // A signed stale claim cannot override the actual DB role.
        using var admin = fixture.Client(adminId, admin: true);
        using var revoked = fixture.Client(revokedId, admin: true);
        using var inactive = fixture.Client(inactiveId);
        using var guest = fixture.Client();
        await Expect(await Send(guest, HttpMethod.Get, My), HttpStatusCode.Unauthorized);

        var pending = await Create(user, Guid.NewGuid(), "10000");
        await Expect(await Send(user, HttpMethod.Post, ReviewPath(pending.Id), Approve, Key()), HttpStatusCode.Forbidden);
        await Expect(await Send(revoked, HttpMethod.Get, Admin + "/topups"), HttpStatusCode.OK);
        await fixture.RevokeAdmin(revokedId);
        await Expect(await Send(revoked, HttpMethod.Post, ReviewPath(pending.Id), Approve, Key()), HttpStatusCode.Forbidden);
        await Expect(await Send(inactive, HttpMethod.Post, My + "/topups", Topup("10000"), Key()), HttpStatusCode.Unauthorized);
        Assert.False(await fixture.Read(db => db.Wallets.AnyAsync(w => w.UserId == inactiveId, Token)));

        var self = await Create(admin, Guid.NewGuid(), "10000");
        await Expect(await Send(admin, HttpMethod.Post, ReviewPath(self.Id), Approve, Key()), HttpStatusCode.Forbidden, "wallet_self_review");
        await Expect(await Send(user, HttpMethod.Post, My + "/topups", Topup("0"), Key()), HttpStatusCode.BadRequest, "wallet_invalid_amount");
        await Expect(await Send(user, HttpMethod.Post, My + "/topups", Topup("10000", "USD"), Key()), HttpStatusCode.BadRequest, "wallet_currency_unsupported");
        await Expect(await Send(user, HttpMethod.Post, My + "/topups", Topup("10000"), "not-a-uuid"), HttpStatusCode.BadRequest, "wallet_invalid_idempotency_key");
        await Expect(await Send(user, HttpMethod.Post, My + "/topups", new { amount = "10000", currency = "VND", status = 1 }, Key()), HttpStatusCode.BadRequest);

        var key = Guid.NewGuid();
        await Create(user, key, "11000");
        await Expect(await Send(user, HttpMethod.Post, My + "/topups", Topup("12000"), key.ToString("D")), HttpStatusCode.Conflict, "idempotency_key_reused");
        await Review(admin, pending.Id, Guid.NewGuid(), Approve);
        await Expect(await Send(admin, HttpMethod.Post, ReviewPath(pending.Id), Approve, Key()), HttpStatusCode.Conflict, "wallet_topup_reviewed");
        await Expect(await Send(admin, HttpMethod.Post, ReviewPath(pending.Id), Reject, Key()), HttpStatusCode.Conflict, "wallet_topup_reviewed");

        await fixture.Read(async db =>
        {
            Assert.Equal(1, await db.Wallets.Where(w => w.UserId == userId).ExecuteUpdateAsync(
                set => set.SetProperty(w => w.Status, WalletStatus.Frozen), Token));
            return true;
        });
        await Expect(await Send(user, HttpMethod.Post, My + "/topups", Topup("10000"), Key()), HttpStatusCode.Conflict, "wallet_frozen");
        Assert.Equal(WalletStatus.Frozen, (await Get<WalletSummary>(user, My)).Status);
        await AssertWallet(userId, balance: 10_000, topups: 2, ledger: 1);
    }

    [WalletSandboxApiFact]
    public async Task HttpConcurrentReplayLostResponseAndUnknownOutcomeDoNotCreditAgain()
    {
        var owner = await fixture.Account();
        var adminId = await fixture.Account(admin: true);
        using var user = fixture.Client(owner);
        using var another = fixture.Client(owner);
        using var admin = fixture.Client(adminId, admin: true);
        var key = Guid.NewGuid();

        var createResponses = await Task.WhenAll(Create(user, key, "10000"), Create(another, key, "10000")).WaitAsync(Token);
        Assert.Equal(createResponses[0], createResponses[1]);
        var topup = createResponses[0];
        var reviewKey = Guid.NewGuid();
        using var lossyAdmin = fixture.Client(adminId, admin: true, interceptor: new DropCompletedReply());
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Send(lossyAdmin, HttpMethod.Post, ReviewPath(topup.Id), Approve, reviewKey.ToString("D")));
        await AssertWallet(owner, balance: 10_000, topups: 1, ledger: 1);
        var original = await Get<WalletOperationReceipt>(admin, ReviewReceipt, reviewKey);
        Assert.Equal(original, await Review(admin, topup.Id, reviewKey, Approve));
        Assert.Equal(topup, await Create(user, key, "10000"));

        var second = await Create(user, Guid.NewGuid(), "20000");
        var keyWithUnknownOutcome = Guid.NewGuid();
        fixture.Faults.Commit.Arm(afterCommit: true,
            onAcknowledgementLost: () => fixture.Faults.Writes.Arm("FROM [dbo].[WalletOperations]"));
        try
        {
            await Expect(await Send(admin, HttpMethod.Post, ReviewPath(second.Id), Approve, keyWithUnknownOutcome.ToString("D")),
                HttpStatusCode.ServiceUnavailable, "operation_outcome_unknown");
            Assert.True(fixture.Faults.Writes.Fired);
        }
        finally { fixture.Faults.Writes.Reset(); }
        await AssertWallet(owner, balance: 30_000, topups: 2, ledger: 2);
        var saved = await Get<WalletOperationReceipt>(admin, ReviewReceipt, keyWithUnknownOutcome);
        Assert.Equal(saved, await Review(admin, second.Id, keyWithUnknownOutcome, Approve));
        await AssertWallet(owner, balance: 30_000, topups: 2, ledger: 2);
    }

    [WalletSandboxApiFact]
    public async Task RealFeatureGateRejectsDisabledUnapprovedAndUnreadyConfigurations()
    {
        var actor = await fixture.Account();
        using var approved = fixture.Client(actor);
        Assert.False((await Get<WalletSummary>(approved, My)).Exists);

        var profile = new WalletSqlHostProfile();
        await Denied("OFF", profile with { Enabled = false }, HttpStatusCode.NotFound, "wallet_unavailable");
        foreach (var catalog in new[] { "GameDistributionPlatformDb", "GameDistributionPlatform_Test", "GameDistributionPlatform_Demo",
            "GameDistributionPlatform_Demo_RestoreCheck", WalletSqlBaseline.RestoreCatalog })
        {
            await Denied(catalog, profile with { AllowedCatalog = catalog, ConnectionCatalog = catalog });
        }
        await Denied("unknown catalog", profile with { ConnectionCatalog = "GameDistributionPlatform_Unknown_WalletFixture" });
        await Denied("protected configured connection with Sandbox allowlist", profile with { ConnectionCatalog = "GameDistributionPlatformDb" });
        await Denied("invalid migration history", profile with { Migration = "20990101000000_UnappliedWalletFixture" }, opens: 1);
        await Denied("server identity mismatch", profile with { AllowedServer = "NotTheSandboxServer" }, opens: 1);
        await Denied("missing maximum balance", profile with { HasLimits = false });
        await Denied("production environment", profile with { Environment = "Production" });
        await Denied("published Demo or Verify safety state", profile with { PublishedDemo = true });

        // Run the exact production readiness query read-only on the known, pre-Wallet copy.
        // No HTTP host uses RestoreCheck as its runtime database.
        var schemaCheck = Assert.IsType<string>(WalletSqlTestHost.DatabaseGuard
            .GetField("SchemaCheck", BindingFlags.Static | BindingFlags.NonPublic)?.GetRawConstantValue());
        await using var restore = new SqlConnection(WalletSqlBaseline.ConnectionString(fixture.RunId, restore: true));
        await restore.OpenAsync(Token);
        await WalletSqlBaseline.VerifySession(restore, Token, restore: true);
        await WalletSqlBaseline.VerifyFingerprint(restore, Token, restore: true);
        await using var command = WalletSqlBaseline.Command(restore, schemaCheck);
        command.Parameters.Add(new SqlParameter("@migration", "20261208081356_AddUserWishlists"));
        Assert.Equal(0, await command.ExecuteScalarAsync(Token));
        Console.WriteLine("GATE E MATRIX invalid Wallet schema: BLOCKED by real readiness predicate on read-only RestoreCheck");

        async Task Denied(string title, WalletSqlHostProfile denied, HttpStatusCode status = HttpStatusCode.ServiceUnavailable,
            string code = "wallet_not_ready", int opens = 0)
        {
            var before = fixture.ConnectionAttempts;
            await using var app = fixture.CreateHost(denied);
            await app.StartAsync(Token);
            using var client = fixture.Client(app, actor);
            await Expect(await Send(client, HttpMethod.Get, My), status, code);
            Assert.Equal(opens, fixture.ConnectionAttempts - before);
            Console.WriteLine($"GATE E MATRIX {title}: {(int)status}, SQL opens {opens}");
        }
    }

    private async Task AssertWallet(Guid owner, decimal balance, int topups, int ledger)
    {
        await fixture.Read(async db =>
        {
            var wallet = await db.Wallets.AsNoTracking().SingleAsync(w => w.UserId == owner, Token);
            Assert.Equal(balance, wallet.Balance);
            Assert.Equal((long)ledger, wallet.LastSequence);
            Assert.Equal(topups, await db.WalletTopupRequests.CountAsync(t => t.WalletId == wallet.Id, Token));
            Assert.Equal(ledger, await db.WalletTransactions.CountAsync(t => t.WalletId == wallet.Id, Token));
            return true;
        });
    }

    private async Task<WalletTopupResponse> Create(HttpClient user, Guid key, string amount)
    {
        using var response = await Send(user, HttpMethod.Post, My + "/topups", Topup(amount), key.ToString("D"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = (await response.Content.ReadFromJsonAsync<WalletTopupResponse>(cancellationToken: Token))!;
        Assert.EndsWith($"/topups/{body.Id:D}", response.Headers.Location?.OriginalString, StringComparison.OrdinalIgnoreCase);
        return body;
    }

    private async Task<WalletOperationReceipt> Review(HttpClient admin, Guid topup, Guid key, object decision)
    {
        using var response = await Send(admin, HttpMethod.Post, ReviewPath(topup), decision, key.ToString("D"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<WalletOperationReceipt>(cancellationToken: Token))!;
    }

    private async Task<T> Get<T>(HttpClient client, string path, Guid? key = null)
    {
        using var response = await Send(client, HttpMethod.Get, path, key: key?.ToString("D"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<T>(cancellationToken: Token))!;
    }

    private async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, object? value = null, string? key = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (value is not null) request.Content = JsonContent.Create(value);
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request, Token);
    }

    private async Task Expect(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            if (code is null) return;
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
            Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
        }
    }

    private static string Key() => Guid.NewGuid().ToString("D");
    private static string ReviewPath(Guid topup) => $"{Admin}/topups/{topup:D}/review";
    private static object Topup(string amount, string currency = "VND") => new { amount, currency };

    private sealed class DropCompletedReply : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var response = await base.SendAsync(request, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            throw new HttpRequestException("Fixture discarded the completed HTTP response.");
        }
    }
}
