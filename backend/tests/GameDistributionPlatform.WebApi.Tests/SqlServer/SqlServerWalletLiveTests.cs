using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

[Collection(WalletSqlCollection.Name)]
[Trait("Database", "SqlServer")]
public sealed partial class SqlServerWalletLiveTests(SqlServerWalletFixture fixture)
{
    private const string My = "/api/v1/wallet/my";
    private const string Admin = "/api/v1/admin/wallet";
    private CancellationToken Token => fixture.Token;

    [WalletSqlFact]
    public async Task ReadDoesNotCreateWalletAndConcurrentFirstRequestsCreateExactlyOne()
    {
        var user = await fixture.Account();
        using var client = fixture.Client(user);
        var before = await client.GetFromJsonAsync<WalletSummary>(My, Token);
        Assert.False(before!.Exists);
        Assert.Equal("0.00", before.Balance);
        Assert.Empty((await State(user)).Wallets);
        var receipts = await Race(
            () => Create(user, "10000", Guid.NewGuid()),
            () => Create(user, "5000000", Guid.NewGuid()));
        Assert.All(receipts, r => Assert.Equal(WalletTopupStatus.Pending, r.Topup.Status));
        var after = await State(user);
        var wallet = Assert.Single(after.Wallets);
        Assert.Equal(user, wallet.UserId);
        Assert.Equal("VND", wallet.Currency);
        Assert.Equal(0m, wallet.Balance);
        Assert.Equal(0, wallet.LastSequence);
        Assert.Equal(8, wallet.RowVersion.Length);
        Assert.Equal(2, after.Topups.Length);
        Assert.Equal(2, after.Operations.Length);
        Assert.Empty(after.Ledger);
        await fixture.Read(async db =>
        {
            db.Wallets.Add(new(user, fixture.Now));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
            SqlConstraint(error, "IX_Wallets_UserId_Currency", 2601);
            return true;
        });
        Assert.Single((await State(user)).Wallets);
    }

    [WalletSqlFact]
    public async Task TopupValidationReplayAndConcurrentDuplicateUseOneDurableReceipt()
    {
        var user = await fixture.Account();
        var invalid = new (string Amount, string Currency, string Code)[]
        {
            ("9999", "VND", "wallet_topup_limits"), ("5000001", "VND", "wallet_topup_limits"),
            ("-1", "VND", "wallet_invalid_amount"), ("0", "VND", "wallet_invalid_amount"),
            ("10000.1", "VND", "wallet_invalid_amount"), ("10k", "VND", "wallet_invalid_amount"),
            ("10000", "USD", "wallet_currency_unsupported")
        };
        foreach (var (amount, currency, code) in invalid)
            await Fails(code, () => Create(user, amount, Guid.NewGuid(), currency));
        Assert.Empty((await State(user)).Wallets);
        var key = Guid.NewGuid();
        var winner = await Race(() => Create(user, "10000", key), () => Create(user, "10000", key));
        Assert.Equal(winner[0], winner[1]);
        await Fails("idempotency_key_reused", () => Create(user, "11000", key));
        var replay = await Create(user, "10000", key);
        Assert.Equal(winner[0], replay);
        var after = await State(user);
        Assert.Equal(0m, Assert.Single(after.Wallets).Balance);
        Assert.Equal(replay.Topup.Id, Assert.Single(after.Topups).Id);
        Assert.Equal(key, Assert.Single(after.Operations).IdempotencyKey);
        Assert.Empty(after.Ledger);
    }

    [WalletSqlFact]
    public async Task AdminReviewApiEnforcesRolesOwnershipPayloadAndAccountStatus()
    {
        var user = await fixture.Account();
        var stranger = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        var revoked = await fixture.Account(admin: true);
        var inactive = await fixture.Account(admin: true, active: false);
        await Fails("wallet_account_inactive", () => Create(inactive));
        Assert.Empty((await State(inactive)).Wallets);
        var topup = (await Create(user)).Topup.Id;
        var selfTopup = (await Create(admin)).Topup.Id;
        using var guestClient = fixture.Client();
        using var userClient = fixture.Client(user);
        using var strangerClient = fixture.Client(stranger);
        using var adminClient = fixture.Client(admin, admin: true);
        using var inactiveClient = fixture.Client(inactive, admin: true);
        using var revokedClient = fixture.Client(revoked, admin: true);
        await fixture.RevokeAdmin(revoked);
        var review = $"{Admin}/topups/{topup:D}/review";
        var approve = new { decision = "approve" };
        await Expect(await Post(guestClient, review, approve), HttpStatusCode.Unauthorized);
        await Expect(await Post(userClient, review, approve), HttpStatusCode.Forbidden);
        await Expect(await Post(revokedClient, review, approve), HttpStatusCode.Forbidden, "wallet_admin_required");
        await Expect(await Post(inactiveClient, review, approve), HttpStatusCode.Unauthorized, "wallet_account_inactive");
        await Expect(await Post(adminClient, $"{Admin}/topups/{selfTopup:D}/review", approve), HttpStatusCode.Forbidden, "wallet_self_review");
        await Expect(await strangerClient.GetAsync($"{My}/topups/{topup:D}", Token), HttpStatusCode.NotFound);
        Assert.False((await strangerClient.GetFromJsonAsync<WalletSummary>(My, Token))!.Exists);
        await Expect(await Post(userClient, $"{My}/topups", new { amount = "10000", currency = "VND", status = 1 }), HttpStatusCode.BadRequest);
        await Expect(await Post(userClient, $"{My}/balance", new { amount = 50000 }), HttpStatusCode.NotFound);
        await Expect(await Post(adminClient, review, approve), HttpStatusCode.OK);
        var after = await State(user);
        Assert.Equal(10_000m, Assert.Single(after.Wallets).Balance);
        Assert.Equal(admin, Assert.Single(after.Topups).ReviewedByUserId);
        Assert.Single(after.Ledger);
        var blocked = await State(admin);
        Assert.Empty(blocked.Ledger);
        Assert.Equal(WalletTopupStatus.Pending, Assert.Single(blocked.Topups).Status);
    }

    [WalletSqlFact]
    public async Task ReviewReplayAndTwoAdminsRaceWithoutDoubleCredit()
    {
        var user = await fixture.Account();
        var a = await fixture.Account(admin: true);
        var b = await fixture.Account(admin: true);
        var first = (await Create(user)).Topup.Id;
        var second = (await Create(user)).Topup.Id;
        var raced = await Race(() => Capture(() => Review(a, first)), () => Capture(() => Review(b, first)));
        var winning = Assert.Single(raced, result => result.Receipt is not null);
        Assert.Equal(WalletTopupStatus.Approved, winning.Receipt!.Topup.Status);
        Assert.Equal("wallet_topup_reviewed", Assert.Single(raced, r => r.Receipt is null).Code);
        var key = Guid.NewGuid();
        var replayRace = await Race(() => Review(a, second, key), () => Review(a, second, key));
        Assert.Equal(replayRace[0], replayRace[1]);
        await Fails("wallet_topup_reviewed", () => Review(a, second));
        await Fails("wallet_topup_reviewed", () => Review(a, second, approve: false));
        var after = await State(user);
        Assert.Equal(20_000m, Assert.Single(after.Wallets).Balance);
        Assert.Equal(new long[] { 1, 2 }, after.Ledger.Select(l => l.Sequence));
        Assert.Equal(2, after.Ledger.Select(l => l.TopupRequestId).Distinct().Count());
    }

    [WalletSqlFact]
    public async Task ApproveVersusRejectAndTerminalRejectionHaveOneFinalDecision()
    {
        var user = await fixture.Account();
        var a = await fixture.Account(admin: true);
        var b = await fixture.Account(admin: true);
        var contested = (await Create(user)).Topup.Id;
        var rejected = (await Create(user)).Topup.Id;
        var race = await Race(() => Capture(() => Review(a, contested)), () => Capture(() => Review(b, contested, approve: false)));
        var won = Assert.Single(race, r => r.Receipt is not null).Receipt!;
        Assert.Equal("wallet_topup_reviewed", Assert.Single(race, r => r.Receipt is null).Code);
        var key = Guid.NewGuid();
        var receipt = await Review(b, rejected, key, approve: false);
        Assert.Equal(receipt, await Review(b, rejected, key, approve: false));
        await Fails("wallet_topup_reviewed", () => Review(a, rejected));
        var after = await State(user);
        Assert.Equal(WalletTopupStatus.Rejected, after.Topups.Single(t => t.Id == rejected).Status);
        Assert.DoesNotContain(after.Ledger, entry => entry.TopupRequestId == rejected);
        Assert.Equal(won.Topup.Status == WalletTopupStatus.Approved ? 1 : 0, after.Ledger.Length);
    }

    [WalletSqlFact]
    public async Task FrozenWalletAndDailyLimitPreventFurtherCredit()
    {
        var user = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        var first = (await Create(user, "5000000")).Topup.Id;
        var second = (await Create(user, "5000000")).Topup.Id;
        var over = (await Create(user, "10000")).Topup.Id;
        var credits = await Race(() => Review(admin, first), () => Review(admin, second));
        Assert.All(credits, r => Assert.Equal(WalletTopupStatus.Approved, r.Topup.Status));
        await Fails("wallet_daily_credit_limit", () => Review(admin, over));
        await fixture.Read(async db =>
        {
            Assert.Equal(1, await db.Wallets.Where(w => w.UserId == user)
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.Status, WalletStatus.Frozen), Token));
            return true;
        });
        await Fails("wallet_frozen", () => Review(admin, over));
        await Fails("wallet_frozen", () => Create(user));
        var after = await State(user);
        Assert.Equal(10_000_000m, Assert.Single(after.Wallets).Balance);
        Assert.Equal(WalletTopupStatus.Pending, after.Topups.Single(t => t.Id == over).Status);
        Assert.Equal(2, after.Ledger.Length);
    }

    [WalletSqlFact]
    public async Task ApproveRollsBackBalanceWhenLedgerReceiptOrDecisionWriteFails()
    {
        var user = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        var topup = (await Create(user)).Topup.Id;
        var key = Guid.NewGuid();
        foreach (var statement in new[] { "INSERT INTO [dbo].[WalletTransactions]", "INSERT INTO [dbo].[WalletOperations]", "UPDATE [dbo].[WalletTopupRequests]" })
        {
            fixture.Faults.Writes.Arm(statement);
            try
            {
                var failure = await Record.ExceptionAsync(() => Review(admin, topup, key));
                Assert.IsType<InvalidOperationException>(failure?.GetBaseException());
                Assert.True(fixture.Faults.Writes.Fired);
            }
            finally { fixture.Faults.Writes.Reset(); }
            await AssertPending(user, admin, topup, key);
        }
        var applied = await Review(admin, topup, key);
        Assert.Equal(WalletTopupStatus.Approved, applied.Topup.Status);
        Assert.Single((await State(user)).Ledger);
    }

    [WalletSqlFact]
    public async Task RealCommitWithLostAcknowledgementRecoversAndPreCommitCancellationFailsClosed()
    {
        var user = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        var topup = (await Create(user)).Topup.Id;
        var key = Guid.NewGuid();
        fixture.Faults.Commit.Arm(afterCommit: false);
        await Fails("operation_outcome_unknown", () => Review(admin, topup, key));
        Assert.NotNull(fixture.Faults.Commit.Interrupted);
        await AssertPending(user, admin, topup, key);

        fixture.Faults.Commit.Arm(afterCommit: true);
        var recovered = await Review(admin, topup, key);
        Assert.NotNull(fixture.Faults.Commit.Interrupted);
        Assert.Equal(recovered, await Review(admin, topup, key));
        var after = await State(user);
        Assert.Equal(10_000m, Assert.Single(after.Wallets).Balance);
        Assert.Single(after.Ledger);
        Assert.Equal(recovered.Id, await fixture.Read(db => db.WalletOperations.Where(o => o.ActorUserId == admin &&
            o.IdempotencyKey == key).Select(o => o.Id).SingleAsync(Token)));

        var anotherTopup = (await Create(user)).Topup.Id;
        var anotherKey = Guid.NewGuid();
        fixture.Faults.Commit.Arm(afterCommit: true,
            onAcknowledgementLost: () => fixture.Faults.Writes.Arm("FROM [dbo].[WalletOperations]"));
        try
        {
            await Fails("operation_outcome_unknown", () => Review(admin, anotherTopup, anotherKey));
            Assert.True(fixture.Faults.Writes.Fired);
        }
        finally { fixture.Faults.Writes.Reset(); }
        Assert.Equal(20_000m, Assert.Single((await State(user)).Wallets).Balance);
        var retry = await Review(admin, anotherTopup, anotherKey);
        Assert.Equal(WalletTopupStatus.Approved, retry.Topup.Status);
        Assert.Equal(2, (await State(user)).Ledger.Length);
    }

    private async Task AssertPending(Guid user, Guid admin, Guid topup, Guid key)
    {
        var after = await State(user);
        var wallet = Assert.Single(after.Wallets);
        Assert.Equal(0, wallet.LastSequence);
        Assert.Equal(0m, wallet.Balance);
        Assert.Equal(WalletTopupStatus.Pending, after.Topups.Single(t => t.Id == topup).Status);
        Assert.Empty(after.Ledger);
        Assert.False(await fixture.Read(db => db.WalletOperations.AnyAsync(o => o.ActorUserId == admin && o.IdempotencyKey == key, Token)));
    }

    private async Task<WalletOperationReceipt> Create(Guid user, string amount = "10000", Guid? key = null, string currency = "VND")
    {
        await using var scope = fixture.Scope();
        return await scope.ServiceProvider.GetRequiredService<IWalletTopupService>().CreateAsync(
            user, key ?? Guid.NewGuid(), new(amount, currency), Token);
    }

    private async Task<WalletOperationReceipt> Review(Guid admin, Guid topup, Guid? key = null, bool approve = true)
    {
        await using var scope = fixture.Scope();
        return await scope.ServiceProvider.GetRequiredService<IWalletTopupService>().ReviewAsync(
            admin, topup, key ?? Guid.NewGuid(), new(approve ? "approve" : "reject", approve ? null : "Gate D test decision"), Token);
    }

    private Task<WalletSnapshot> State(Guid user) => fixture.Read(async db =>
    {
        var wallets = await db.Wallets.AsNoTracking().Where(w => w.UserId == user).ToArrayAsync(Token);
        var ids = wallets.Select(w => w.Id).ToArray();
        return new WalletSnapshot(wallets,
            await db.WalletTopupRequests.AsNoTracking().Where(t => ids.Contains(t.WalletId)).ToArrayAsync(Token),
            await db.WalletTransactions.AsNoTracking().Where(t => ids.Contains(t.WalletId)).OrderBy(t => t.Sequence).ToArrayAsync(Token),
            await db.WalletOperations.AsNoTracking().Where(o => o.ActorUserId == user).ToArrayAsync(Token));
    });

    private static async Task Fails(string code, Func<Task> action) =>
        Assert.Equal(code, (await Assert.ThrowsAsync<WalletException>(action)).Code);

    private static async Task<(WalletOperationReceipt? Receipt, string? Code)> Capture(Func<Task<WalletOperationReceipt>> action)
    {
        try { return (await action(), null); }
        catch (WalletException error) { return (null, error.Code); }
    }

    private async Task<T[]> Race<T>(Func<Task<T>> first, Func<Task<T>> second)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<T> Participant(Func<Task<T>> action)
        {
            await start.Task.WaitAsync(Token);
            return await action();
        }
        var tasks = new[] { Participant(first), Participant(second) };
        start.SetResult();
        return await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(22), Token);
    }

    private async Task<HttpResponseMessage> Post(HttpClient client, string url, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        return await client.SendAsync(request, Token);
    }

    private async Task Expect(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            if (code is null) return;
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
            Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        }
    }

    private sealed record WalletSnapshot(Domain.Entities.Wallet[] Wallets, Domain.Entities.WalletTopupRequest[] Topups,
        Domain.Entities.WalletTransaction[] Ledger, Domain.Entities.WalletOperation[] Operations);
}
