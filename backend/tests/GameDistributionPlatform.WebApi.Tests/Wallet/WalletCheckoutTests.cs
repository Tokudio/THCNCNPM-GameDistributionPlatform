using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.WalletTests;

public sealed class WalletCheckoutTests
{
    private const string Orders = "/api/v1/orders";
    private const string Receipt = "/api/v1/wallet/my/operations/wallet-checkout";
    private const decimal StartingBalance = 200000m;
    private const decimal OrderTotal = 125000.50m;

    [Fact]
    public async Task CheckoutUsesOrderSnapshotAndCommitsDebitPaymentOwnershipAndReceipt()
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        var key = Key();
        using var response = await Pay(client, entry.OrderId, key);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.String, json.RootElement.GetProperty("amount").ValueKind);
        var paid = json.Deserialize<WalletCheckoutReceipt>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(("125000.50", "74999.50", entry.GameId, OrderStatus.Paid, PaymentStatus.Succeeded),
            (paid.Amount, paid.BalanceAfter, paid.OwnedGameId, paid.OrderStatus, paid.PaymentStatus));
        await host.WithDb(async db =>
        {
            var payment = await db.Payments.SingleAsync();
            Assert.Equal((entry.OrderId, PaymentMethod.Wallet, OrderTotal, "VND", 1),
                (payment.OrderId, payment.Method, payment.Amount, payment.Currency, payment.AttemptNumber));
            Assert.Equal(payment.Id, paid.PaymentId);
            var ledger = await db.WalletTransactions.SingleAsync();
            Assert.Equal((paid.WalletTransactionId, payment.Id, paid.Id, OrderTotal, StartingBalance, StartingBalance - OrderTotal, 1L),
                (ledger.Id, ledger.PaymentId!.Value, ledger.WalletOperationId, ledger.Amount, ledger.BalanceBefore, ledger.BalanceAfter, ledger.Sequence));
            var receipt = await db.WalletOperations.SingleAsync();
            Assert.Equal((payment.Id, entry.UserId, WalletOperationType.WalletCheckout),
                (receipt.ResourceId, receipt.ActorUserId, receipt.Operation));
            var order = await db.Orders.SingleAsync();
            Assert.Equal(OrderStatus.Paid, order.Status);
            Assert.Equal(paid.CompletedAtUtc, order.PaidAt);
            Assert.Equal(entry.GameId, (await db.UserLibraries.SingleAsync()).GameId);
            var notification = await db.Notifications.SingleAsync(n => n.UserId == entry.UserId);
            Assert.Equal(NotificationType.MockPurchase, notification.Type);
            Assert.Equal($"/library/{entry.GameId:D}", notification.TargetUrl);
        });
        var freshOrder = await client.GetFromJsonAsync<OrderResponse>($"{Orders}/{entry.OrderId}");
        Assert.True(freshOrder!.OwnershipGranted);
        Assert.Equal(PaymentMethod.Wallet, freshOrder.PaymentMethod);
        using var library = await client.GetAsync($"/api/v1/library/my/{entry.GameId}");
        Assert.Equal(HttpStatusCode.OK, library.StatusCode);

        // A later balance change must not rewrite the original receipt's BalanceAfter.
        await host.WithDb(async db => await db.Wallets.ExecuteUpdateAsync(
            update => update.SetProperty(w => w.Balance, 99000m)));
        Assert.Equal(paid, await WalletPayment(client, entry.OrderId, key));
        using var read = await Lookup(client, key);
        Assert.Equal(paid, await read.Content.ReadFromJsonAsync<WalletCheckoutReceipt>());
        await AssertAmounts(host, 99000m, OrderStatus.Paid, walletWrites: 1);
        using var other = host.For(await host.CreateAccountAsync());
        await Problem(await Lookup(other, key), HttpStatusCode.NotFound, "wallet_operation_not_found");
    }

    [Fact]
    public async Task AnonymousOtherOwnerInactiveAndInvalidInputsCannotCharge()
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        using var guest = host.CreateClient();
        using var other = host.For(await host.CreateAccountAsync());
        await Problem(await Pay(guest, entry.OrderId), HttpStatusCode.Unauthorized);
        await Problem(await Pay(other, entry.OrderId), HttpStatusCode.NotFound, "wallet_order_not_found");
        await Problem(await Pay(client, Guid.NewGuid()), HttpStatusCode.NotFound, "wallet_order_not_found");
        await Problem(await Pay(client, entry.OrderId, "invalid"), HttpStatusCode.BadRequest, "wallet_invalid_idempotency_key");
        await Problem(await Pay(client, entry.OrderId, payload: new { amount = 1, userId = entry.UserId }),
            HttpStatusCode.BadRequest, "wallet_unexpected_body");
        await host.WithDb(async db => await db.Users.Where(u => u.Id == entry.UserId)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, false)));
        await Problem(await Pay(client, entry.OrderId), HttpStatusCode.Unauthorized);
        await AssertAmounts(host, StartingBalance, OrderStatus.Pending);
    }

    [Theory]
    [InlineData("wallet_order_paid", OrderStatus.Paid)]
    [InlineData("wallet_order_cancelled", OrderStatus.Cancelled)]
    [InlineData("wallet_order_ineligible", OrderStatus.Pending, "VND", 0)]
    [InlineData("wallet_currency_unsupported", OrderStatus.Pending, "USD", 125000)]
    [InlineData("wallet_game_unavailable", OrderStatus.Pending, "VND", 125000, GameStatus.Archived)]
    public async Task IneligibleOrdersLeaveNoSideEffects(string code, OrderStatus status, string currency = "VND",
        int total = 125000, GameStatus published = GameStatus.Published)
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host, status: status, price: total, currency: currency, gameStatus: published);
        using var client = host.For(entry.UserId);
        await Problem(await Pay(client, entry.OrderId), HttpStatusCode.Conflict, code);
        await AssertAmounts(host, StartingBalance, status);
    }

    [Theory]
    [InlineData("wallet_not_found", null, false, HttpStatusCode.NotFound)]
    [InlineData("wallet_frozen", 200000, true, HttpStatusCode.Conflict)]
    [InlineData("insufficient_funds", 10000, false, HttpStatusCode.Conflict)]
    public async Task MissingFrozenOrUnderfundedWalletDoesNotCharge(string code, int? balance, bool frozen, HttpStatusCode status)
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host, balance: balance, frozen: frozen);
        using var client = host.For(entry.UserId);
        await Problem(await Pay(client, entry.OrderId), status, code);
        await AssertAmounts(host, balance, OrderStatus.Pending);
    }

    [Fact]
    public async Task ExistingOwnershipOrPaymentAttemptPreventsWalletDebit()
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        await host.WithDb(async db =>
        {
            var item = await db.OrderItems.SingleAsync();
            db.UserLibraries.Add(new UserLibrary { UserId = entry.UserId, GameId = entry.GameId, OrderItemId = item.Id });
            await db.SaveChangesAsync();
        });
        await Problem(await Pay(client, entry.OrderId), HttpStatusCode.Conflict, "game_already_owned");
        await host.WithDb(async db =>
        {
            db.Payments.Add(new Payment { OrderId = entry.OrderId, Amount = OrderTotal, Method = PaymentMethod.VnPay,
                Status = PaymentStatus.Succeeded, IdempotencyKey = "preexisting" });
            await db.SaveChangesAsync();
        });
        await Problem(await Pay(client, entry.OrderId), HttpStatusCode.Conflict, "wallet_order_ineligible");
        await AssertAmounts(host, StartingBalance, OrderStatus.Pending, ownership: 1, payments: 1);
    }

    [Fact]
    public async Task PendingOrderWithUnfinishedVnPayAttempt_CanSwitchToMockOrWalletSafely_AndBlocksPaidOrRefunded()
    {
        using var host = new WalletTestHost();
        var mockEntry = await Seed(host);
        using var mockClient = host.For(mockEntry.UserId);
        await host.WithDb(async db =>
        {
            db.Payments.Add(new Payment
            {
                OrderId = mockEntry.OrderId,
                Amount = OrderTotal,
                Currency = "VND",
                Method = PaymentMethod.VnPay,
                Status = PaymentStatus.Pending,
                AttemptNumber = 1,
                IdempotencyKey = "vnpay:unfinished-1",
            });
            await db.SaveChangesAsync();
        });

        using var switchedMock = await Mock(mockClient, mockEntry.OrderId, MockPaymentOutcome.Success);
        Assert.Equal(HttpStatusCode.OK, switchedMock.StatusCode);

        // Second payment attempt via Wallet on already-Paid order must be blocked.
        await Problem(await Pay(mockClient, mockEntry.OrderId), HttpStatusCode.Conflict, "wallet_order_paid");

        // Second order: unfinished VNPay attempt -> switch to Wallet succeeds cleanly & marks old Pending attempt Failed.
        var walletEntry = await Seed(host);
        using var walletClient = host.For(walletEntry.UserId);
        await host.WithDb(async db =>
        {
            db.Payments.Add(new Payment
            {
                OrderId = walletEntry.OrderId,
                Amount = OrderTotal,
                Currency = "VND",
                Method = PaymentMethod.VnPay,
                Status = PaymentStatus.Pending,
                AttemptNumber = 1,
                IdempotencyKey = "vnpay:unfinished-2",
            });
            await db.SaveChangesAsync();
        });

        using var switchedWallet = await Pay(walletClient, walletEntry.OrderId);
        Assert.Equal(HttpStatusCode.OK, switchedWallet.StatusCode);
        await host.WithDb(async db =>
        {
            var payments = await db.Payments.Where(p => p.OrderId == walletEntry.OrderId).OrderBy(p => p.AttemptNumber).ToListAsync();
            Assert.Equal(2, payments.Count);
            Assert.Equal(PaymentStatus.Failed, payments[0].Status);
            Assert.Equal(PaymentMethod.Wallet, payments[1].Method);
            Assert.Equal(PaymentStatus.Succeeded, payments[1].Status);
            Assert.Equal(2, payments[1].AttemptNumber);
        });

        // Refunded order must never accept another Mock or Wallet payment.
        await host.WithDb(async db =>
        {
            var order = await db.Orders.SingleAsync(o => o.Id == walletEntry.OrderId);
            order.Status = OrderStatus.Refunded;
            await db.SaveChangesAsync();
        });
        using var mockOnRefunded = await Mock(walletClient, walletEntry.OrderId, MockPaymentOutcome.Success);
        Assert.Equal(HttpStatusCode.Conflict, mockOnRefunded.StatusCode);
        await Problem(await Pay(walletClient, walletEntry.OrderId), HttpStatusCode.Conflict, "wallet_order_refunded");
    }

    [Fact]
    public async Task FeatureOffAndCheckoutNotReadyDoNotChangeMockBehavior()
    {
        using var off = new WalletTestHost(enabled: false);
        var entry = await Seed(off);
        using var customer = off.For(entry.UserId);
        await Problem(await Pay(customer, entry.OrderId), HttpStatusCode.NotFound, "wallet_unavailable");
        using var mocked = await Mock(customer, entry.OrderId, MockPaymentOutcome.Success);
        Assert.Equal(HttpStatusCode.OK, mocked.StatusCode);
        await AssertAmounts(off, StartingBalance, OrderStatus.Paid, ownership: 1, payments: 1);

        using var blocked = new WalletTestHost(checkoutReady: false);
        var second = await Seed(blocked);
        using var viewer = blocked.For(second.UserId);
        await Problem(await Pay(viewer, second.OrderId), HttpStatusCode.ServiceUnavailable, "wallet_not_ready");
        await AssertAmounts(blocked, StartingBalance, OrderStatus.Pending);
    }

    [Fact]
    public async Task SameKeyForAnotherOrderConflictsAndDifferentKeyCannotPayATerminalOrder()
    {
        using var host = new WalletTestHost();
        var first = await Seed(host);
        var second = await AddOrder(host, first.UserId, OrderStatus.Pending, OrderTotal, "VND", GameStatus.Published);
        using var client = host.For(first.UserId);
        var key = Key();
        await WalletPayment(client, first.OrderId, key);
        await Problem(await Pay(client, second.OrderId, key), HttpStatusCode.Conflict, "idempotency_key_reused");
        await Problem(await Pay(client, first.OrderId), HttpStatusCode.Conflict, "wallet_order_paid");
        await host.WithDb(async db =>
        {
            Assert.Single(await db.WalletTransactions.ToListAsync());
            Assert.Single(await db.Payments.ToListAsync());
            Assert.Equal(OrderStatus.Pending, (await db.Orders.FindAsync(second.OrderId))!.Status);
        });
    }

    [Theory]
    [InlineData(MockPaymentOutcome.Success, "wallet_order_paid", OrderStatus.Paid, 1)]
    [InlineData(MockPaymentOutcome.Failure, "wallet_order_cancelled", OrderStatus.Cancelled, 0)]
    public async Task MockBeforeWalletPreservesTheWinningMockDecision(MockPaymentOutcome outcome, string code,
        OrderStatus status, int ownership)
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        using var mock = await Mock(client, entry.OrderId, outcome);
        Assert.Equal(HttpStatusCode.OK, mock.StatusCode);
        await Problem(await Pay(client, entry.OrderId), HttpStatusCode.Conflict, code);
        await AssertAmounts(host, StartingBalance, status, ownership: ownership, payments: 1);
    }

    [Theory]
    [InlineData(MockPaymentOutcome.Success)]
    [InlineData(MockPaymentOutcome.Failure)]
    public async Task WalletBeforeMockKeepsOrderPaidAndOwnershipUnique(MockPaymentOutcome outcome)
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        await WalletPayment(client, entry.OrderId);
        await Problem(await Mock(client, entry.OrderId, outcome), HttpStatusCode.Conflict);
        await AssertAmounts(host, StartingBalance - OrderTotal, OrderStatus.Paid, walletWrites: 1);
    }

    [Theory]
    [InlineData("wallet")]
    [InlineData("same-key")]
    [InlineData("mock-success")]
    [InlineData("mock-failure")]
    public async Task ConcurrentPaymentsSerializeInSeparateSqliteConnections(string second)
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var first = host.For(entry.UserId);
        using var other = host.For(entry.UserId);
        var key = Key();
        var responses = await Task.WhenAll(
            Task.Run(() => Pay(first, entry.OrderId, key)),
            Task.Run(() => second switch
            {
                "wallet" => Pay(other, entry.OrderId),
                "same-key" => Pay(other, entry.OrderId, key),
                "mock-success" => Mock(other, entry.OrderId, MockPaymentOutcome.Success),
                _ => Mock(other, entry.OrderId, MockPaymentOutcome.Failure),
            }));
        try
        {
            if (second == "same-key")
            {
                Assert.All(responses, result => Assert.Equal(HttpStatusCode.OK, result.StatusCode));
                Assert.Equal(await responses[0].Content.ReadFromJsonAsync<WalletCheckoutReceipt>(),
                    await responses[1].Content.ReadFromJsonAsync<WalletCheckoutReceipt>());
                await AssertAmounts(host, StartingBalance - OrderTotal, OrderStatus.Paid, walletWrites: 1);
                return;
            }
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
            if (responses[0].IsSuccessStatusCode || second == "wallet")
                await AssertAmounts(host, StartingBalance - OrderTotal, OrderStatus.Paid, walletWrites: 1);
            else
                await AssertAmounts(host, StartingBalance, second == "mock-failure" ? OrderStatus.Cancelled : OrderStatus.Paid,
                    ownership: second == "mock-success" ? 1 : 0, payments: 1);
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    [Theory]
    [InlineData("Payments")]
    [InlineData("UserLibraries")]
    [InlineData("WalletOperations")]
    [InlineData("WalletTransactions")]
    public async Task InsertFailureAfterDebitRollsBackEverythingAndSameKeyCanRetry(string table)
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        var key = Key();
        host.WriteFault.Table = table;
        await Problem(await Pay(client, entry.OrderId, key), HttpStatusCode.InternalServerError);
        Assert.Null(host.WriteFault.Table);
        await AssertAmounts(host, StartingBalance, OrderStatus.Pending);
        await Problem(await Lookup(client, key), HttpStatusCode.NotFound, "wallet_operation_not_found");
        await WalletPayment(client, entry.OrderId, key);
        await AssertAmounts(host, StartingBalance - OrderTotal, OrderStatus.Paid, walletWrites: 1);
    }

    [Fact]
    public async Task LostAcknowledgementFindsCommittedReceiptAndBeforeCommitFailureFailsClosed()
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        var key = Key();
        host.CommitFault.CancelBeforeCommit = true;
        await Problem(await Pay(client, entry.OrderId, key), HttpStatusCode.ServiceUnavailable, "operation_outcome_unknown");
        Assert.NotNull(host.CommitFault.InterruptedContext);
        await AssertAmounts(host, StartingBalance, OrderStatus.Pending);

        host.CommitFault.LoseAcknowledgement = true;
        var committed = await WalletPayment(client, entry.OrderId, key);
        using var read = await Lookup(client, key);
        Assert.Equal(committed, await read.Content.ReadFromJsonAsync<WalletCheckoutReceipt>());
        Assert.Equal(committed, await WalletPayment(client, entry.OrderId, key));
        await AssertAmounts(host, StartingBalance - OrderTotal, OrderStatus.Paid, walletWrites: 1);
    }

    [Fact]
    public async Task FilteredIndexRejectsSecondSuccessAcrossPaymentMethods()
    {
        using var host = new WalletTestHost();
        var entry = await Seed(host);
        using var client = host.For(entry.UserId);
        await WalletPayment(client, entry.OrderId);
        await host.WithDb(async db =>
        {
            db.Payments.Add(new Payment { OrderId = entry.OrderId, Amount = OrderTotal, Currency = "VND",
                Method = PaymentMethod.Mock, Status = PaymentStatus.Succeeded, AttemptNumber = 2,
                IdempotencyKey = "different-key" });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        });
        await AssertAmounts(host, StartingBalance - OrderTotal, OrderStatus.Paid, walletWrites: 1);
    }

    private static async Task AssertAmounts(WalletTestHost host, decimal? balance, OrderStatus status,
        int walletWrites = 0, int ownership = 0, int payments = 0)
    {
        await host.WithDb(async db =>
        {
            var wallet = await db.Wallets.SingleOrDefaultAsync();
            Assert.Equal(balance, wallet?.Balance);
            Assert.Equal(balance.HasValue ? (long?)walletWrites : null, wallet?.LastSequence);
            Assert.Equal(status, (await db.Orders.SingleAsync()).Status);
            Assert.Equal(walletWrites, await db.WalletTransactions.CountAsync());
            Assert.Equal(walletWrites, await db.WalletOperations.CountAsync());
            Assert.Equal(ownership + walletWrites, await db.UserLibraries.CountAsync());
            Assert.Equal(payments + walletWrites, await db.Payments.CountAsync());
        });
    }

    private static async Task<WalletCheckoutReceipt> WalletPayment(HttpClient client, Guid id, string? key = null)
    {
        using var response = await Pay(client, id, key);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WalletCheckoutReceipt>())!;
    }

    private static async Task<HttpResponseMessage> Pay(HttpClient client, Guid id, string? key = null, object? payload = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Orders}/{id}/wallet-payment");
        request.Headers.Add("Idempotency-Key", key ?? Key());
        if (payload is not null) request.Content = JsonContent.Create(payload);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> Lookup(HttpClient client, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Receipt);
        request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> Mock(HttpClient client, Guid id, MockPaymentOutcome outcome) =>
        client.PostAsJsonAsync($"{Orders}/{id}/mock-payment", new { outcome });

    private static async Task Problem(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode}: {body}");
            if (code is not null) Assert.Contains("\"code\":\"" + code + "\"", body, StringComparison.Ordinal);
        }
    }

    private static string Key() => Guid.NewGuid().ToString("D");

    private static async Task<FixtureOrder> Seed(WalletTestHost host, decimal? balance = StartingBalance,
        OrderStatus status = OrderStatus.Pending, decimal price = OrderTotal, string currency = "VND",
        GameStatus gameStatus = GameStatus.Published, bool frozen = false)
    {
        var user = await host.CreateAccountAsync();
        if (balance.HasValue)
        {
            await host.WithDb(async db =>
            {
                var wallet = new Wallet(user, host.Clock.Now.UtcDateTime);
                db.Wallets.Add(wallet);
                await db.SaveChangesAsync();
                await db.Wallets.Where(row => row.Id == wallet.Id).ExecuteUpdateAsync(update => update
                    .SetProperty(row => row.Balance, balance.Value)
                    .SetProperty(row => row.Status, frozen ? WalletStatus.Frozen : WalletStatus.Active));
            });
        }
        return await AddOrder(host, user, status, price, currency, gameStatus);
    }

    private static async Task<FixtureOrder> AddOrder(WalletTestHost host, Guid user, OrderStatus status, decimal total,
        string currency, GameStatus gameStatus)
    {
        var game = new Game { Title = "Wallet game", Slug = "wallet-" + Guid.NewGuid().ToString("N"),
            Price = 399999m, Status = gameStatus };
        var order = new Order { UserId = user, Status = status, TotalAmount = total, Currency = currency };
        order.OrderCode = "ORD-" + order.Id.ToString("N");
        order.Items.Add(new OrderItem { GameId = game.Id, GameTitle = game.Title, UnitPrice = total });
        await host.WithDb(async db =>
        {
            db.Games.Add(game);
            db.Orders.Add(order);
            await db.SaveChangesAsync();
        });
        return new(user, order.Id, game.Id);
    }

    private sealed record FixtureOrder(Guid UserId, Guid OrderId, Guid GameId);
}
