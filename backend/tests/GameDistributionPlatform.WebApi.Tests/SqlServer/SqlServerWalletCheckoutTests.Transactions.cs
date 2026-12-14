using System.Data;
using System.Net;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

public sealed partial class SqlServerWalletCheckoutTests
{
    private async Task WalletRaces()
    {
        var same = await NewScenario();
        using var user = fixture.Client(same.Owner);
        var pair = await Compete(() => Pay(user, same.Order, Guid.NewGuid()), () => Pay(user, same.Order, Guid.NewGuid()));
        Assert.Equal(1, pair.Count(r => r.StatusCode == HttpStatusCode.OK));
        var receipt = await Success<WalletCheckoutReceipt>(pair.Single(r => r.IsSuccessStatusCode));
        await Expect(pair.Single(r => !r.IsSuccessStatusCode), 409, "wallet_order_paid");
        await VerifyPaid(same, PaymentMethod.Wallet, Credit - Cost, 2, receipt);

        var enough = await NewScenario();
        var another = await NewScenario(owner: enough.Owner, funding: 0);
        using var solvent = fixture.Client(enough.Owner);
        var both = await Compete(() => Pay(solvent, enough.Order, Guid.NewGuid()),
            () => Pay(solvent, another.Order, Guid.NewGuid()));
        var payments = new[] { await Success<WalletCheckoutReceipt>(both[0]), await Success<WalletCheckoutReceipt>(both[1]) };
        Assert.Equal(new[] { "29999.50", "9999.00" }, payments.Select(p => p.BalanceAfter).Order().ToArray());
        await VerifyPaid(enough, PaymentMethod.Wallet, Credit - 2 * Cost, 3);
        await VerifyPaid(another, PaymentMethod.Wallet, Credit - 2 * Cost, 3);

        var limited = await NewScenario(funding: 30_000);
        var second = await NewScenario(owner: limited.Owner, funding: 0);
        using var buyer = fixture.Client(limited.Owner);
        var contenders = await Compete(() => Pay(buyer, limited.Order, Guid.NewGuid()), () => Pay(buyer, second.Order, Guid.NewGuid()));
        var winner = await Success<WalletCheckoutReceipt>(Assert.Single(contenders, r => r.IsSuccessStatusCode));
        await Expect(Assert.Single(contenders, r => !r.IsSuccessStatusCode), 409, "insufficient_funds");
        var paid = winner.OrderId == limited.Order ? limited : second;
        var unpaid = paid == limited ? second : limited;
        await VerifyPaid(paid, PaymentMethod.Wallet, 30_000 - Cost, 2, winner);
        Assert.Equal(new Snapshot(OrderStatus.Pending, Cost, 30_000 - Cost, 2, 0, 0, 0, 0, 0), await ReadState(unpaid));
    }

    private async Task MockRaces()
    {
        var mockFirst = await NewScenario();
        using (var user = fixture.Client(mockFirst.Owner))
        {
            await Success<MockPaymentResponse>(await Mock(user, mockFirst.Order));
            await Expect(await Pay(user, mockFirst.Order, Guid.NewGuid()), 409, "wallet_order_paid");
            await VerifyPaid(mockFirst, PaymentMethod.Mock, Credit, 1);
        }

        var walletFirst = await NewScenario();
        using (var user = fixture.Client(walletFirst.Owner))
        {
            var receipt = await WalletPay(user, walletFirst.Order, Guid.NewGuid());
            await Expect(await Mock(user, walletFirst.Order), 409);
            await Expect(await Mock(user, walletFirst.Order, MockPaymentOutcome.Failure), 409);
            await VerifyPaid(walletFirst, PaymentMethod.Wallet, Credit - Cost, 2, receipt);
        }

        var cancelled = await NewScenario();
        using (var user = fixture.Client(cancelled.Owner))
        {
            var failure = await Success<MockPaymentResponse>(await Mock(user, cancelled.Order, MockPaymentOutcome.Failure));
            Assert.Equal(OrderStatus.Cancelled, failure.OrderStatus);
            await Expect(await Pay(user, cancelled.Order, Guid.NewGuid()), 409, "wallet_order_cancelled");
            Assert.Equal(new Snapshot(OrderStatus.Cancelled, Cost, Credit, 1, 1, 0, 0, 0, 0), await ReadState(cancelled));
        }

        var crossHost = await NewScenario();
        await using var independent = fixture.CreateHost(fixture.MainProfile);
        await independent.StartAsync(Token);
        using var wallet = fixture.Client(crossHost.Owner);
        using var mock = fixture.Client(independent, crossHost.Owner);
        var contenders = await Compete(() => Pay(wallet, crossHost.Order, Guid.NewGuid()), () => Mock(mock, crossHost.Order));
        Assert.Equal(1, contenders.Count(response => response.IsSuccessStatusCode));
        if (contenders[0].IsSuccessStatusCode)
        {
            var receipt = await Success<WalletCheckoutReceipt>(contenders[0]);
            await Expect(contenders[1], 409);
            await VerifyPaid(crossHost, PaymentMethod.Wallet, Credit - Cost, 2, receipt);
        }
        else
        {
            await Expect(contenders[0], 409, "wallet_order_paid");
            await Success<MockPaymentResponse>(contenders[1]);
            await VerifyPaid(crossHost, PaymentMethod.Mock, Credit, 1);
        }
        Console.WriteLine("CHECKOUT CROSS HOST PASS two isolated TestServers in one process");

        var failureRace = await NewScenario();
        using var client = fixture.Client(failureRace.Owner);
        var outcomes = await Compete(() => Pay(client, failureRace.Order, Guid.NewGuid()),
            () => Mock(client, failureRace.Order, MockPaymentOutcome.Failure));
        Assert.Equal(1, outcomes.Count(response => response.IsSuccessStatusCode));
        if (outcomes[0].IsSuccessStatusCode)
        {
            var receipt = await Success<WalletCheckoutReceipt>(outcomes[0]);
            await Expect(outcomes[1], 409);
            await VerifyPaid(failureRace, PaymentMethod.Wallet, Credit - Cost, 2, receipt);
        }
        else
        {
            await Expect(outcomes[0], 409, "wallet_order_cancelled");
            await Success<MockPaymentResponse>(outcomes[1]);
            Assert.Equal(new Snapshot(OrderStatus.Cancelled, Cost, Credit, 1, 1, 0, 0, 0, 0), await ReadState(failureRace));
        }
    }

    private async Task FilteredUniqueIndex()
    {
        foreach (var (first, next) in new[] { (PaymentMethod.Mock, PaymentMethod.Wallet),
                     (PaymentMethod.Wallet, PaymentMethod.Mock), (PaymentMethod.Wallet, PaymentMethod.Wallet) })
        {
            var scenario = await NewScenario(funding: 0);
            await fixture.Read(async db =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, Token);
                db.Payments.Add(new Payment { OrderId = scenario.Order, Amount = Cost, Method = first, Status = PaymentStatus.Succeeded,
                    IdempotencyKey = Guid.NewGuid().ToString("D"), AttemptNumber = 1 });
                db.Payments.Add(new Payment { OrderId = scenario.Order, Amount = Cost, Method = next, Status = PaymentStatus.Failed,
                    IdempotencyKey = Guid.NewGuid().ToString("D"), AttemptNumber = 2 });
                Assert.Equal(2, await db.SaveChangesAsync(Token));
                db.Payments.Add(new Payment { OrderId = scenario.Order, Amount = Cost, Method = next, Status = PaymentStatus.Succeeded,
                    IdempotencyKey = Guid.NewGuid().ToString("D"), AttemptNumber = 3 });
                var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
                var sql = Assert.IsType<SqlException>(error.GetBaseException());
                Assert.Contains(sql.Number, new[] { 2601, 2627 });
                Assert.Contains("IX_Payments_OrderId_Succeeded", sql.Message, StringComparison.OrdinalIgnoreCase);
                await transaction.RollbackAsync(Token);
                return true;
            });
            Assert.Equal(new Snapshot(OrderStatus.Pending, Cost, null, null, 0, 0, 0, 0, 0), await ReadState(scenario));
        }

        var contested = await NewScenario();
        using var user = fixture.Client(contested.Owner);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var rawSession = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var trace = fixture.Trace.Watch(contested.Owner, contested.Order, Credit - Cost, 2);
        trace.BeforeCommit = async (transaction, token) =>
        {
            ready.TrySetResult();
            var waiter = await rawSession.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            var connection = transaction.Connection!;
            await using var query = WalletSqlBaseline.Command(connection,
                "SELECT CONVERT(int,blocking_session_id) FROM sys.dm_exec_requests WHERE session_id=@session;", transaction);
            query.Parameters.AddWithValue("@session", waiter);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            while (!Equals(connection.ServerProcessId, await query.ExecuteScalarAsync(deadline.Token)))
                await Task.Delay(25, deadline.Token);
        };

        async Task DuplicateWriter()
        {
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(9), Token);
            await fixture.Read(async db =>
            {
                await using var pending = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, Token);
                var transaction = Assert.IsType<SqlTransaction>(pending.GetDbTransaction());
                var sql = transaction.Connection!;
                await using var command = WalletSqlBaseline.Command(sql, """
                    INSERT INTO dbo.Payments (Id,OrderId,Amount,Currency,Status,Method,AttemptNumber,IdempotencyKey,CreatedAt,CompletedAt)
                    VALUES (NEWID(),@order,@amount,'VND',1,0,2,CONVERT(varchar(36),NEWID()),SYSUTCDATETIME(),SYSUTCDATETIME());
                    """, transaction);
                command.Parameters.AddWithValue("@order", contested.Order);
                command.Parameters.AddWithValue("@amount", Cost);
                rawSession.TrySetResult(sql.ServerProcessId);
                try
                {
                    var conflict = await Assert.ThrowsAsync<SqlException>(async () => await command.ExecuteNonQueryAsync(Token));
                    Assert.Contains(conflict.Number, new[] { 2601, 2627 });
                    Assert.Contains("IX_Payments_OrderId_Succeeded", conflict.Message, StringComparison.OrdinalIgnoreCase);
                }
                finally { await pending.RollbackAsync(CancellationToken.None); }
                return true;
            });
        }

        var pendingPayment = WalletPay(user, contested.Order, Guid.NewGuid());
        await Task.WhenAll(pendingPayment, DuplicateWriter());
        Assert.True(trace.Committed);
        fixture.Trace.Clear();
        await VerifyPaid(contested, PaymentMethod.Wallet, Credit - Cost, 2, await pendingPayment);
        Console.WriteLine("CHECKOUT FILTERED INDEX PASS competing SQL writer blocked until Checkout committed, then rejected");
    }

    private async Task Rollback()
    {
        await using var faultHost = fixture.CreateHost(fixture.MainProfile with { SingleStatement = true });
        await faultHost.StartAsync(Token);
        foreach (var point in new[] { "debit", "ledger", "payment", "order", "library", "receipt", "commit", "unique", "cancellation" })
        {
            var scenario = await NewScenario();
            using var buyer = fixture.Client(faultHost, scenario.Owner);
            var key = Guid.NewGuid();
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
            var expected = await ReadState(scenario);
            var trace = fixture.Trace.Watch(scenario.Owner, scenario.Order, Credit - Cost, 2, point, cancellation);
            try
            {
                if (point == "commit") fixture.Faults.Commit.Arm(afterCommit: false);
                if (point == "cancellation")
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Pay(buyer, scenario.Order, key,
                        cancellationToken: cancellation.Token));
                else if (point == "commit")
                {
                    await Expect(await Pay(buyer, scenario.Order, key), 503, "operation_outcome_unknown");
                    Assert.NotNull(fixture.Faults.Commit.Interrupted);
                }
                else if (point == "unique")
                    await Expect(await Pay(buyer, scenario.Order, key), 409, "wallet_operation_conflict");
                else
                    await Expect(await Pay(buyer, scenario.Order, key), 500);
                Assert.NotNull(trace.Transaction);
                Assert.False(trace.Committed);
                Assert.True(trace.Fired || point == "commit");
            }
            finally { fixture.Trace.Clear(); }
            Assert.Equal(expected, await ReadState(scenario));
            await Expect(await Send(buyer, HttpMethod.Get, Receipts, key: key), 404, "wallet_operation_not_found");
            Console.WriteLine($"CHECKOUT ROLLBACK {point} PASS");
        }
    }

    private async Task UnknownOutcome()
    {
        var lost = await NewScenario();
        using var discard = fixture.Client(lost.Owner, interceptor: new DropSuccess());
        using var buyer = fixture.Client(lost.Owner);
        var key = Guid.NewGuid();
        await Assert.ThrowsAsync<HttpRequestException>(() => Pay(discard, lost.Order, key));
        var receipt = await Get<WalletCheckoutReceipt>(buyer, Receipts, key);
        Assert.Equal(receipt, await WalletPay(buyer, lost.Order, key));
        await VerifyPaid(lost, PaymentMethod.Wallet, Credit - Cost, 2, receipt);

        var recovered = await NewScenario();
        using var recoveryClient = fixture.Client(recovered.Owner);
        fixture.Faults.Commit.Arm(afterCommit: true);
        var recoveredReceipt = await WalletPay(recoveryClient, recovered.Order, Guid.NewGuid());
        Assert.NotNull(fixture.Faults.Commit.Interrupted);
        await VerifyPaid(recovered, PaymentMethod.Wallet, Credit - Cost, 2, recoveredReceipt);

        var unknown = await NewScenario();
        using var unknownClient = fixture.Client(unknown.Owner);
        var unknownKey = Guid.NewGuid();
        fixture.Faults.Commit.Arm(afterCommit: true, () => fixture.Trace.FailNextReceiptRead = true);
        await Expect(await Pay(unknownClient, unknown.Order, unknownKey), 503, "operation_outcome_unknown");
        Assert.True(fixture.Trace.ReceiptReadFailed);
        Assert.NotNull(fixture.Trace.RecoveryContext);
        Assert.NotSame(fixture.Faults.Commit.Interrupted, fixture.Trace.RecoveryContext);
        var retry = await WalletPay(unknownClient, unknown.Order, unknownKey);
        Assert.Equal(retry, await Get<WalletCheckoutReceipt>(unknownClient, Receipts, unknownKey));
        await VerifyPaid(unknown, PaymentMethod.Wallet, Credit - Cost, 2, retry);
    }

    private sealed class DropSuccess : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return response;
            response.Dispose();
            throw new HttpRequestException("Gate 13.7A discarded the completed response.");
        }
    }

    private async Task Security()
    {
        var scenario = await NewScenario();
        var state = await ReadState(scenario);
        using var owner = fixture.Client(scenario.Owner);
        using var guest = fixture.Client();
        using var expired = fixture.ExpiredClient(scenario.Owner);
        using var other = fixture.Client(await fixture.Account());
        using var admin = fixture.Client(adminId, admin: true);
        foreach (var user in new[] { guest, expired })
            await Expect(await Pay(user, scenario.Order, Guid.NewGuid()), 401);
        guest.DefaultRequestHeaders.Authorization = new("Bearer", "invalid-wallet-fixture-token");
        await Expect(await Pay(guest, scenario.Order, Guid.NewGuid()), 401);
        foreach (var user in new[] { other, admin })
            await Expect(await Pay(user, scenario.Order, Guid.NewGuid()), 404, "wallet_order_not_found");

        await using (var disabled = fixture.CreateHost(fixture.MainProfile with { Enabled = false }))
        {
            await disabled.StartAsync(Token);
            using var client = fixture.Client(disabled, scenario.Owner);
            await Expect(await Pay(client, scenario.Order, Guid.NewGuid()), 404, "wallet_unavailable");
        }

        foreach (var catalog in new[] { "GameDistributionPlatformDb", "GameDistributionPlatform_Test",
                     "GameDistributionPlatform_Demo", "GameDistributionPlatform_Demo_RestoreCheck", WalletSqlBaseline.RestoreCatalog })
        {
            await using var protectedHost = fixture.CreateHost(fixture.MainProfile with { AllowedCatalog = catalog,
                ConnectionCatalog = catalog, RefreshIdentity = false });
            await protectedHost.StartAsync(Token);
            var before = fixture.ConnectionAttempts;
            using var client = fixture.Client(protectedHost, scenario.Owner);
            await Expect(await Send(client, HttpMethod.Get, Receipts, key: Guid.NewGuid()), 503, "wallet_not_ready");
            Assert.Equal(before, fixture.ConnectionAttempts);
        }

        using var inactive = fixture.Client(await fixture.Account(active: false));
        await Expect(await Pay(inactive, scenario.Order, Guid.NewGuid()), 401);
        await fixture.Read(async db =>
        {
            Assert.Equal(1, await db.Users.Where(user => user.Id == scenario.Owner && user.UserName!.StartsWith(fixture.Prefix))
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, false), Token));
            return true;
        });
        await Expect(await Pay(owner, scenario.Order, Guid.NewGuid()), 401);
        Assert.Equal(state, await ReadState(scenario));
    }
}
