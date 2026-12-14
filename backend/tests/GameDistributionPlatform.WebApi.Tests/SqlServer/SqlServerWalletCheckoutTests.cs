using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

[Collection(WalletCheckoutSqlCollection.Name)]
[Trait("Database", "SqlServer")]
public sealed partial class SqlServerWalletCheckoutTests(SqlServerWalletCheckoutFixture fixture)
{
    private const string Orders = "/api/v1/orders";
    private const string Library = "/api/v1/library/my";
    private const string Receipts = "/api/v1/wallet/my/operations/wallet-checkout";
    private const decimal Cost = 20_000.50m;
    private const decimal Credit = 50_000m;
    internal const string ContinueFrom = "GDP_WALLET_CHECKOUT_SQL_START_GROUP";
    private Guid adminId;
    private Guid fundingAdmin;
    private int creditsPrepared;
    private CancellationToken Token => fixture.Token;

    // A critical failure stops every later write group for this run.
    [WalletCheckoutSqlFact]
    public async Task Gate137A_CheckoutAgainstApprovedSqlServer()
    {
        (string Id, Func<Task> Run)[] groups =
        [
            ("A", SuccessAndTransaction), ("B", SnapshotAndBody), ("C", Eligibility), ("D", Idempotency),
            ("E", WalletRaces), ("F", MockRaces), ("G", FilteredUniqueIndex), ("H", Rollback),
            ("I", UnknownOutcome), ("J", Security), ("K", ExistingFlows)
        ];
        var start = Environment.GetEnvironmentVariable(ContinueFrom) ?? "A";
        var index = Array.FindIndex(groups, group => group.Id == start);
        Assert.True(index >= 0, $"BLOCKED. {ContinueFrom} must identify a group A–K.");
        if (index > 0) Console.WriteLine($"CHECKOUT CONTINUATION from {start}; earlier groups not run in this RunId.");
        adminId = await fixture.Account(admin: true);
        foreach (var group in groups.Skip(index)) await Group(group.Id, group.Run);
    }

    private async Task Group(string id, Func<Task> verify)
    {
        Console.WriteLine($"CHECKOUT GROUP {id} START");
        try { await verify(); }
        finally { fixture.Trace.Clear(); }
        await fixture.ReconcileCheckout();
        Console.WriteLine($"CHECKOUT GROUP {id} PASS");
    }

    private async Task SuccessAndTransaction()
    {
        var scenario = await NewScenario();
        using var buyer = fixture.Client(scenario.Owner);
        var trace = fixture.Trace.Watch(scenario.Owner, scenario.Order, Credit - Cost, 2);
        var key = Guid.NewGuid();
        using var response = await Pay(buyer, scenario.Order, key);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var receipt = await Success<WalletCheckoutReceipt>(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("20000.50", receipt.Amount);
        Assert.Equal("29999.50", receipt.BalanceAfter);
        Assert.Equal(scenario.Order, receipt.OrderId);
        Assert.Equal(scenario.Game, receipt.OwnedGameId);
        Assert.Equal(OrderStatus.Paid, receipt.OrderStatus);
        Assert.Equal(PaymentStatus.Succeeded, receipt.PaymentStatus);
        Assert.True(trace.Committed);
        Assert.Equal(new[] { "ledger", "library", "order", "payment", "receipt" }, trace.Tables.Order().ToArray());
        fixture.Trace.Clear();
        await VerifyPaid(scenario, PaymentMethod.Wallet, Credit - Cost, 2, receipt);
        Assert.Equal(receipt, await Get<WalletCheckoutReceipt>(buyer, Receipts, key));
        var library = await Get<LibraryGameDetailResponse>(buyer, $"{Library}/{scenario.Game:D}");
        Assert.True(library.IsOwned);
        Assert.Equal(scenario.Game, library.GameId);
        Console.WriteLine("CHECKOUT TRANSACTION PASS Serializable, one SQL transaction, debit observed before EF DML, MARS off, savepoints available, nonretrying strategy");
    }

    private async Task SnapshotAndBody()
    {
        var scenario = await NewScenario();
        using var buyer = fixture.Client(scenario.Owner);
        var before = await ReadState(scenario);
        await fixture.Read(async db =>
        {
            Assert.Equal(1, await db.Games.Where(g => g.Id == scenario.Game && g.Slug.StartsWith(fixture.Prefix))
                .ExecuteUpdateAsync(s => s.SetProperty(g => g.Price, 999_999m), Token));
            return true;
        });
        foreach (var body in new object[] { new { }, new { userId = Guid.NewGuid() }, new { amount = "0.01" },
                     new { paymentStatus = 1 } })
            await Expect(await Pay(buyer, scenario.Order, Guid.NewGuid(), body), 400, "wallet_unexpected_body");
        Assert.Equal(before, await ReadState(scenario));
        var receipt = await WalletPay(buyer, scenario.Order, Guid.NewGuid());
        Assert.Equal("20000.50", receipt.Amount);
        await VerifyPaid(scenario, PaymentMethod.Wallet, Credit - Cost, 2, receipt);
    }

    private async Task Eligibility()
    {
        var noWallet = await NewScenario(funding: 0);
        await Denied(noWallet, 404, "wallet_not_found");
        var low = await NewScenario(funding: 10_000);
        await Denied(low, 409, "insufficient_funds");
        var frozen = await NewScenario();
        await fixture.Read(async db =>
        {
            Assert.Equal(1, await db.Wallets.Where(w => w.UserId == frozen.Owner)
                .ExecuteUpdateAsync(s => s.SetProperty(w => w.Status, WalletStatus.Frozen), Token));
            return true;
        });
        await Denied(frozen, 409, "wallet_frozen");

        var wrongCurrency = await NewScenario(funding: 0, currency: "USD");
        await Denied(wrongCurrency, 409, "wallet_currency_unsupported");
        var cancelled = await NewScenario(funding: 0);
        using (var buyer = fixture.Client(cancelled.Owner))
            await Success<MockPaymentResponse>(await Mock(buyer, cancelled.Order, MockPaymentOutcome.Failure));
        await Denied(cancelled, 409, "wallet_order_cancelled");

        var free = await NewScenario(funding: 0, price: 0);
        Assert.Equal(OrderStatus.Paid, (await ReadState(free)).Status);
        await Denied(free, 409, "wallet_order_paid");
        await VerifyPaid(free, null, null, null);

        var pendingFree = await NewScenario(funding: 0);
        await fixture.Read(async db =>
        {
            Assert.Equal(1, await db.Orders.Where(o => o.Id == pendingFree.Order && o.UserId == pendingFree.Owner)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.TotalAmount, 0m), Token));
            return true;
        });
        await Denied(pendingFree, 409, "wallet_order_ineligible");

        var owned = await NewScenario();
        var previous = await NewScenario(owner: owned.Owner, game: owned.Game, direct: true, funding: 0);
        using (var buyer = fixture.Client(owned.Owner))
            await Success<MockPaymentResponse>(await Mock(buyer, previous.Order));
        await Denied(owned, 409, "game_already_owned");

        var otherwiseValid = await NewScenario();
        using var active = fixture.Client(otherwiseValid.Owner);
        var before = await ReadState(otherwiseValid);
        await Expect(await Pay(active, Guid.NewGuid(), Guid.NewGuid()), 404, "wallet_order_not_found");
        await Expect(await Send(active, HttpMethod.Post, $"{Orders}/{otherwiseValid.Order:D}/wallet-payment", rawKey: "bad-key"),
            400, "wallet_invalid_idempotency_key");
        Assert.Equal(before, await ReadState(otherwiseValid));
    }

    private async Task Idempotency()
    {
        var first = await NewScenario();
        var second = await NewScenario(owner: first.Owner, funding: 0);
        using var client = fixture.Client(first.Owner);
        var key = Guid.NewGuid();
        var receipt = await WalletPay(client, first.Order, key);
        Assert.Equal(receipt, await WalletPay(client, first.Order, key));
        await Expect(await Pay(client, second.Order, key), 409, "idempotency_key_reused");
        await Expect(await Pay(client, first.Order, Guid.NewGuid()), 409, "wallet_order_paid");
        await VerifyPaid(first, PaymentMethod.Wallet, Credit - Cost, 2, receipt);
        Assert.Equal(OrderStatus.Pending, (await ReadState(second)).Status);

        var concurrent = await NewScenario();
        using var other = fixture.Client(concurrent.Owner);
        var sameKey = Guid.NewGuid();
        var pair = await Compete(() => Pay(other, concurrent.Order, sameKey), () => Pay(other, concurrent.Order, sameKey));
        using var left = pair[0];
        using var right = pair[1];
        var original = await Success<WalletCheckoutReceipt>(left);
        Assert.Equal(original, await Success<WalletCheckoutReceipt>(right));
        await VerifyPaid(concurrent, PaymentMethod.Wallet, Credit - Cost, 2, original);
    }

    private async Task ExistingFlows()
    {
        var scenario = await NewScenario();
        using var owner = fixture.Client(scenario.Owner);
        using var admin = fixture.Client(adminId, admin: true);
        var reused = await Success<OrderResponse>(await Send(owner, HttpMethod.Post, Orders, new { gameId = scenario.Game }));
        Assert.Equal(scenario.Order, reused.Id);
        Assert.Equal(Cost, reused.TotalAmount);
        var receipt = await WalletPay(owner, scenario.Order, Guid.NewGuid());
        var order = await Get<OrderResponse>(owner, $"{Orders}/{scenario.Order:D}");
        Assert.True(order.OwnershipGranted);
        Assert.Equal(PaymentMethod.Wallet, order.PaymentMethod);
        var detail = await Get<AdminOrderDetailResponse>(admin, $"/api/v1/admin/orders/{scenario.Order:D}");
        Assert.Equal(PaymentMethod.Wallet, Assert.Single(detail.Payments).Method);
        Assert.Equal(2, (int)Assert.Single(detail.Payments).Method);
        var library = await Get<PageResponse<LibraryGameResponse>>(owner, Library);
        Assert.Contains(library.Items, game => game.GameId == scenario.Game);
        var info = await Get<LibraryDownloadInfoResponse>(owner, $"{Library}/{scenario.Game:D}/download-info");
        Assert.Equal(scenario.Game, info.GameId);
        Assert.True(info.IsOwned);
        using var visitor = fixture.Client(await fixture.Account());
        await Expect(await Send(visitor, HttpMethod.Get, $"{Library}/{scenario.Game:D}/download-info"), 404, "library_game_not_found");
        await Expect(await Send(visitor, HttpMethod.Get, $"{Library}/{scenario.Game:D}/download"), 404, "library_game_not_found");
        await VerifyPaid(scenario, PaymentMethod.Wallet, Credit - Cost, 2, receipt);

        var mock = await NewScenario(funding: 0);
        using var mockBuyer = fixture.Client(mock.Owner);
        var first = await Success<MockPaymentResponse>(await Mock(mockBuyer, mock.Order));
        Assert.Equal(first, await Success<MockPaymentResponse>(await Mock(mockBuyer, mock.Order)));
        await VerifyPaid(mock, PaymentMethod.Mock, null, null);
        var free = await NewScenario(funding: 0, price: 0);
        await VerifyPaid(free, null, null, null);
    }

    private sealed record Scenario(Guid Owner, Guid Order, Guid Game);

    private async Task<Scenario> NewScenario(decimal funding = Credit, decimal price = Cost, string currency = "VND",
        Guid? owner = null, Guid? game = null, bool direct = false)
    {
        var buyer = owner ?? await fixture.Account();
        var gameId = game ?? await fixture.Read(async db =>
        {
            var slug = fixture.Prefix + Guid.NewGuid().ToString("N");
            var entity = new Game { Slug = slug, Title = slug, Description = "Wallet Sandbox fixture", Price = price,
                Currency = currency, Status = GameStatus.Published };
            db.Games.Add(entity);
            await db.SaveChangesAsync(Token);
            return entity.Id;
        });
        using var user = fixture.Client(buyer);
        if (funding > 0)
        {
            if (creditsPrepared++ % 12 == 0) fundingAdmin = await fixture.Account(admin: true);
            using var admin = fixture.Client(fundingAdmin, admin: true);
            var topup = await Success<WalletTopupResponse>(await Send(user, HttpMethod.Post, "/api/v1/wallet/my/topups",
                new { amount = funding.ToString("0", CultureInfo.InvariantCulture), currency = "VND" }, Guid.NewGuid()));
            await Success<WalletOperationReceipt>(await Send(admin, HttpMethod.Post, $"/api/v1/admin/wallet/topups/{topup.Id:D}/review",
                new { decision = "approve" }, Guid.NewGuid()));
        }
        if (direct)
            return await fixture.Read(async db =>
            {
                var order = new Order { UserId = buyer, Currency = currency, TotalAmount = price, Status = OrderStatus.Pending };
                order.OrderCode = $"ORD-{order.Id:N}";
                order.Items.Add(new OrderItem { GameId = gameId, GameTitle = "Wallet Sandbox fixture", UnitPrice = price });
                db.Orders.Add(order);
                await db.SaveChangesAsync(Token);
                return new Scenario(buyer, order.Id, gameId);
            });
        using var created = await Send(user, HttpMethod.Post, Orders, new { gameId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Success<OrderResponse>(created);
        return new Scenario(buyer, body.Id, gameId);
    }

    private Task<HttpResponseMessage> Pay(HttpClient user, Guid order, Guid key, object? body = null,
        CancellationToken cancellationToken = default) =>
        Send(user, HttpMethod.Post, $"{Orders}/{order:D}/wallet-payment", body, key, limited: cancellationToken);

    private async Task<WalletCheckoutReceipt> WalletPay(HttpClient user, Guid order, Guid key) =>
        await Success<WalletCheckoutReceipt>(await Pay(user, order, key));

    private Task<HttpResponseMessage> Mock(HttpClient user, Guid order, MockPaymentOutcome outcome = MockPaymentOutcome.Success) =>
        Send(user, HttpMethod.Post, $"{Orders}/{order:D}/mock-payment", new { outcome });

    private async Task<T> Get<T>(HttpClient user, string path, Guid? key = null) =>
        await Success<T>(await Send(user, HttpMethod.Get, path, key: key));

    private async Task<HttpResponseMessage> Send(HttpClient user, HttpMethod method, string path, object? body = null,
        Guid? key = null, string? rawKey = null, CancellationToken limited = default)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body);
        if ((rawKey ?? key?.ToString("D")) is { } value) request.Headers.Add("Idempotency-Key", value);
        return await user.SendAsync(request, limited.CanBeCanceled ? limited : Token);
    }

    private async Task<T> Success<T>(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.True(response.IsSuccessStatusCode, $"Unexpected HTTP {(int)response.StatusCode}, code {await ErrorCode(response)}.");
            return (await response.Content.ReadFromJsonAsync<T>(cancellationToken: Token))!;
        }
    }

    private async Task Expect(HttpResponseMessage response, int status, string? code = null)
    {
        using (response)
        {
            var actual = await ErrorCode(response);
            Assert.True((int)response.StatusCode == status, $"Expected HTTP {status}; got {(int)response.StatusCode}, code {actual}.");
            if (code is not null) Assert.Equal(code, actual);
        }
    }

    private async Task<string?> ErrorCode(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "application/problem+json") return null;
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.False(body.RootElement.TryGetProperty("stackTrace", out _));
        return body.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    private async Task Denied(Scenario scenario, int status, string code)
    {
        var before = await ReadState(scenario);
        using var user = fixture.Client(scenario.Owner);
        await Expect(await Pay(user, scenario.Order, Guid.NewGuid()), status, code);
        Assert.Equal(before, await ReadState(scenario));
    }

    private sealed record Snapshot(OrderStatus Status, decimal Total, decimal? Balance, long? Sequence, int Payments,
        int Successes, int Ownership, int Debits, int Receipts);

    private Task<Snapshot> ReadState(Scenario scenario) => fixture.Read(async db =>
    {
        var order = await db.Orders.AsNoTracking().Include(o => o.Payments).SingleAsync(o => o.Id == scenario.Order, Token);
        var wallet = await db.Wallets.AsNoTracking().SingleOrDefaultAsync(w => w.UserId == scenario.Owner, Token);
        var ids = order.Payments.Select(p => p.Id).ToArray();
        return new Snapshot(order.Status, order.TotalAmount, wallet?.Balance, wallet?.LastSequence, order.Payments.Count,
            order.Payments.Count(p => p.Status == PaymentStatus.Succeeded),
            await db.UserLibraries.CountAsync(l => l.UserId == scenario.Owner && l.GameId == scenario.Game, Token),
            await db.WalletTransactions.CountAsync(t => t.PaymentId.HasValue && ids.Contains(t.PaymentId.Value), Token),
            await db.WalletOperations.CountAsync(o => o.ActorUserId == scenario.Owner && o.Operation == WalletOperationType.WalletCheckout &&
                ids.Contains(o.ResourceId), Token));
    });

    private async Task VerifyPaid(Scenario scenario, PaymentMethod? method, decimal? balance, long? sequence,
        WalletCheckoutReceipt? receipt = null)
    {
        var after = await ReadState(scenario);
        var hasPayment = method.HasValue ? 1 : 0;
        var debit = method == PaymentMethod.Wallet ? 1 : 0;
        Assert.Equal(new Snapshot(OrderStatus.Paid, after.Total, balance, sequence, hasPayment, hasPayment, 1, debit, debit), after);
        await fixture.Read(async db =>
        {
            if (method is null) return true;
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.OrderId == scenario.Order, Token);
            Assert.Equal(method, payment.Method);
            Assert.Equal(after.Total, payment.Amount);
            if (receipt is null) return true;
            var entry = await db.WalletTransactions.AsNoTracking().SingleAsync(t => t.PaymentId == payment.Id, Token);
            Assert.Equal(receipt.PaymentId, payment.Id);
            Assert.Equal(receipt.WalletTransactionId, entry.Id);
            Assert.Equal(receipt.Id, entry.WalletOperationId);
            Assert.Equal(balance, entry.BalanceAfter);
            return true;
        });
    }

    private async Task<HttpResponseMessage[]> Compete(Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second)
    {
        var race = fixture.Trace.StartRace();
        try
        {
            var pair = await Task.WhenAll(first(), second());
            Assert.Equal(2, race.Sessions.Count);
            var transactions = race.Sessions.Values.ToArray();
            Assert.NotSame(transactions[0], transactions[1]);
            Console.WriteLine("CHECKOUT RACE acquired separate SQL sessions " + string.Join(',', race.Sessions.Keys.Order()));
            return pair;
        }
        finally { fixture.Trace.Clear(); }
    }
}
