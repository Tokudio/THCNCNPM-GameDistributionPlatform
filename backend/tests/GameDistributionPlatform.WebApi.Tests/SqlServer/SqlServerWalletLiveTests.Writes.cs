using System.Data;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

public sealed partial class SqlServerWalletLiveTests
{
    [WalletSqlFact]
    public async Task RealBalanceWriterRejectsInvalidFrozenTrackedSequenceAndOverLimitWrites()
    {
        var user = await fixture.Account();
        var stranger = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        var first = (await Create(user)).Topup.Id;
        var wallet = Assert.Single((await State(user)).Wallets);
        var writer = new SqlServerWalletBalanceWriter();
        await Rollback(async db =>
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => writer.CreditAsync(db, wallet.Id, user, 0, 20_000, fixture.Now, Token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => writer.DebitAsync(db, wallet.Id, user, -1, fixture.Now, Token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => writer.DebitAsync(db, wallet.Id, user, 0.001m, fixture.Now, Token));
            await Fails("wallet_balance_limit", () => writer.CreditAsync(db, wallet.Id, user, 21_000, 20_000, fixture.Now, Token));
            await Fails("insufficient_funds", () => writer.DebitAsync(db, wallet.Id, user, 1, fixture.Now, Token));
            await Fails("wallet_not_found", () => writer.DebitAsync(db, wallet.Id, stranger, 1, fixture.Now, Token));
            await db.Wallets.SingleAsync(w => w.Id == wallet.Id, Token);
            await Assert.ThrowsAsync<InvalidOperationException>(() => writer.CreditAsync(db, wallet.Id, user, 1, 20_000, fixture.Now, Token));
        });
        await Rollback(async db =>
        {
            await db.Wallets.Where(w => w.Id == wallet.Id).ExecuteUpdateAsync(s => s.SetProperty(w => w.Status, WalletStatus.Frozen), Token);
            await Fails("wallet_frozen", () => writer.CreditAsync(db, wallet.Id, user, 100, 20_000, fixture.Now, Token));
            await Fails("wallet_frozen", () => writer.DebitAsync(db, wallet.Id, user, 100, fixture.Now, Token));
        });
        await Rollback(async db =>
        {
            await db.Wallets.Where(w => w.Id == wallet.Id).ExecuteUpdateAsync(s => s.SetProperty(w => w.LastSequence, long.MaxValue - 1), Token);
            var last = await writer.CreditAsync(db, wallet.Id, user, 1, 20_000, fixture.Now, Token);
            Assert.Equal(long.MaxValue, last.Sequence);
            await Assert.ThrowsAsync<InvalidOperationException>(() => writer.CreditAsync(db, wallet.Id, user, 1, 20_000, fixture.Now, Token));
            await Assert.ThrowsAsync<InvalidOperationException>(() => writer.DebitAsync(db, wallet.Id, user, 1, fixture.Now, Token));
        });
        await Rollback(async db =>
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE dbo.Wallets SET Currency={"USD"} WHERE Id={wallet.Id}", Token));
            SqlConstraint(error, "CK_Wallets_Currency", 547);
        });
        var unchanged = Assert.Single((await State(user)).Wallets);
        Assert.Equal(0m, unchanged.Balance);
        Assert.Equal(0, unchanged.LastSequence);
        await Review(admin, first);
        Assert.Equal(10_000m, Assert.Single((await State(user)).Wallets).Balance);
    }

    [WalletSqlFact]
    public async Task DebitRollsBackThenCommitsExactBalanceAndRejectsInsufficientBalance()
    {
        var user = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        await Review(admin, (await Create(user, "20000")).Topup.Id);
        var wallet = Assert.Single((await State(user)).Wallets);
        var order = await NewOrder(user, 10_000);
        var exact = await NewOrder(user, 20_000);
        Assert.NotNull(await Debit(user, wallet.Id, order, 10_000, commit: false));
        Assert.Equal(20_000m, Assert.Single((await State(user)).Wallets).Balance);
        Assert.False(await fixture.Read(db => db.Payments.AnyAsync(p => p.OrderId == order, Token)));
        Assert.Null(await Debit(user, wallet.Id, order, 20_001));
        var posted = await Debit(user, wallet.Id, exact, 20_000);
        Assert.NotNull(posted);
        Assert.Equal((20_000m, 0m, 2L), (posted.Before, posted.After, posted.Sequence));
        Assert.Null(await Debit(user, wallet.Id, order, 1));
        var after = await State(user);
        Assert.Equal(0m, Assert.Single(after.Wallets).Balance);
        Assert.Equal(new long[] { 1, 2 }, after.Ledger.Select(t => t.Sequence));
    }

    [WalletSqlFact]
    public async Task DebitRaceAllowsOneWriterAndConcurrentCreditDoesNotLoseAnUpdate()
    {
        var user = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        await Review(admin, (await Create(user)).Topup.Id);
        var wallet = Assert.Single((await State(user)).Wallets);
        var first = await NewOrder(user, 8_000);
        var second = await NewOrder(user, 8_000);
        var lockAcquired = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseLock = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstDebit = Debit(user, wallet.Id, first, 8_000, afterBalanceWrite: async sessionId =>
        {
            lockAcquired.SetResult(sessionId);
            await releaseLock.Task.WaitAsync(TimeSpan.FromSeconds(6), Token);
        });
        Task<WalletBalanceChange?>? secondDebit = null;
        try
        {
            var winner = await lockAcquired.Task.WaitAsync(TimeSpan.FromSeconds(6), Token);
            secondDebit = Debit(user, wallet.Id, second, 8_000);
            var waitType = await ObserveBlockedWalletRequest(winner);
            Console.WriteLine($"GATE D WALLET LOCK {waitType}");
        }
        finally
        {
            releaseLock.TrySetResult();
            if (secondDebit is not null) await Task.WhenAll(firstDebit, secondDebit);
            else await firstDebit;
        }
        var race = new[] { await firstDebit, await secondDebit! };
        Assert.Single(race.OfType<WalletBalanceChange>());
        Assert.Equal(2_000m, Assert.Single((await State(user)).Wallets).Balance);
        var credit = (await Create(user)).Topup.Id;
        var third = await NewOrder(user, 1_000);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<WalletBalanceChange?> Take()
        {
            await start.Task.WaitAsync(Token);
            return await Debit(user, wallet.Id, third, 1_000);
        }
        async Task<WalletOperationReceipt> Add()
        {
            await start.Task.WaitAsync(Token);
            return await Review(admin, credit);
        }
        var debitTask = Take();
        var creditTask = Add();
        start.SetResult();
        await Task.WhenAll(debitTask, creditTask).WaitAsync(TimeSpan.FromSeconds(22), Token);
        Assert.NotNull(await debitTask);
        var after = await State(user);
        Assert.Equal(11_000m, Assert.Single(after.Wallets).Balance);
        Assert.Equal(new long[] { 1, 2, 3, 4 }, after.Ledger.Select(t => t.Sequence));
    }

    [WalletSqlFact]
    public async Task LedgerSqlConstraintsRejectDuplicateSourcesCrossWalletCreditAndInvalidArithmetic()
    {
        var user = await fixture.Account();
        var other = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        var source = (await Create(user, "20000")).Topup.Id;
        var unposted = (await Create(user)).Topup.Id;
        var otherSource = (await Create(other)).Topup.Id;
        await Review(admin, source);
        var walletId = Assert.Single((await State(user)).Wallets).Id;
        await Debit(user, walletId, await NewOrder(user, 10_000), 10_000);
        var after = await State(user);
        var credit = after.Ledger.Single(t => t.Type == WalletTransactionType.TopupCredit);
        var debit = after.Ledger.Single(t => t.Type == WalletTransactionType.PurchaseDebit);
        await Attempt("IX_WalletTransactions_TopupRequestId", 2601, 0, 3, source, null, 10_001, null);
        await Attempt("IX_WalletTransactions_PaymentId", 2601, 1, 3, null, debit.PaymentId, 9_999, null);
        await Attempt("IX_WalletTransactions_WalletOperationId", 2601, 0, 3, unposted, null, 10_001, credit.WalletOperationId);
        await Attempt("FK_WalletTransactions_WalletTopupRequests_WalletId_TopupRequestId", 547, 0, 3, otherSource, null, 10_001, null);
        await Attempt("CK_WalletTransactions_SourceAndBalance", 547, 0, 3, unposted, null, 10_002, null);
        await Attempt("CK_WalletTransactions_Money", 547, 0, 3, unposted, null, 10_000, null, amount: 0);
        Assert.Equal(after.Ledger.Select(l => l.Id), (await State(user)).Ledger.Select(l => l.Id));

        async Task Attempt(string constraint, int number, int type, long sequence, Guid? topup,
            Guid? payment, decimal balanceAfter, Guid? operationId, decimal amount = 1)
        {
            await Rollback(async db =>
            {
                if (!operationId.HasValue)
                {
                    var operation = FixtureDebitReceipt(user, Guid.NewGuid());
                    db.WalletOperations.Add(operation);
                    await db.SaveChangesAsync(Token);
                    operationId = operation.Id;
                }
                var ex = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO dbo.WalletTransactions
                    (Id,WalletId,WalletOperationId,Type,Amount,BalanceBefore,BalanceAfter,Sequence,TopupRequestId,PaymentId,PostedAtUtc)
                    VALUES ({Guid.NewGuid()},{walletId},{operationId.Value},{type},{amount},{10_000m},{balanceAfter},
                    {sequence},{topup},{payment},{fixture.Now})
                    """, Token));
                SqlConstraint(ex, constraint, number);
            });
        }
    }

    [WalletSqlFact]
    public async Task RealReceiptUniqueViolationRollsBackAfterLedgerInsert()
    {
        var user = await fixture.Account();
        var admin = await fixture.Account(admin: true);
        var topup = (await Create(user, "20000")).Topup.Id;
        await Review(admin, topup);
        var baseline = await State(user);
        var wallet = Assert.Single(baseline.Wallets);
        var existing = Assert.Single(baseline.Operations);
        var order = await NewOrder(user, 5_000);
        await Rollback(async db =>
        {
            var updated = await new SqlServerWalletBalanceWriter().DebitAsync(db, wallet.Id, user, 5_000, fixture.Now, Token);
            var payment = NewPayment(order, 5_000, 1, PaymentStatus.Succeeded, PaymentMethod.VnPay);
            var receipt = FixtureDebitReceipt(user, payment.Id);
            var ledger = new WalletTransaction(wallet.Id, receipt.Id, WalletTransactionType.PurchaseDebit,
                5_000, updated.Before, updated.After, updated.Sequence, null, payment.Id, updated.UpdatedAtUtc);
            db.Payments.Add(payment);
            db.WalletOperations.Add(receipt);
            db.WalletTransactions.Add(ledger);
            await db.SaveChangesAsync(Token);
            Assert.True(await db.WalletTransactions.AsNoTracking().AnyAsync(t => t.Id == ledger.Id, Token));

            db.WalletOperations.Add(new WalletOperation(user, existing.Operation, existing.IdempotencyKey,
                existing.RequestHash, existing.FingerprintVersion, existing.ResourceId, existing.OutcomeCode,
                existing.HttpStatus, existing.ReceiptVersion, fixture.Now));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
            SqlConstraint(error, "IX_WalletOperations_ActorUserId_Operation_IdempotencyKey", 2601);
        });
        var after = await State(user);
        Assert.Equal(wallet.Balance, Assert.Single(after.Wallets).Balance);
        Assert.Equal(wallet.LastSequence, Assert.Single(after.Wallets).LastSequence);
        Assert.Equal(Assert.Single(baseline.Ledger).Id, Assert.Single(after.Ledger).Id);
        Assert.Equal(existing.Id, Assert.Single(after.Operations).Id);
        Assert.False(await fixture.Read(db => db.Payments.AnyAsync(p => p.OrderId == order, Token)));
    }

    [WalletSqlFact]
    public async Task PaymentIndexRejectsSecondSuccessAcrossMethodsAndUnderConcurrentInserts()
    {
        var user = await fixture.Account();
        var order = await NewOrder(user, 10_000);
        await PaymentWrite(order, 1, PaymentStatus.Failed, PaymentMethod.Mock);
        await PaymentWrite(order, 2, PaymentStatus.Failed, PaymentMethod.VnPay);
        await PaymentWrite(order, 3, PaymentStatus.Succeeded, PaymentMethod.Mock);
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => PaymentWrite(order, 4, PaymentStatus.Succeeded, PaymentMethod.VnPay));
        SqlConstraint(duplicate, "IX_Payments_OrderId_Succeeded", 2601);

        var contested = await NewOrder(user, 10_000);
        var outcomes = await Race(() => TryPayment(1, PaymentMethod.Mock), () => TryPayment(2, PaymentMethod.VnPay));
        Assert.Single(outcomes, ok => ok);
        Assert.Equal(2, await fixture.Read(db => db.Payments.CountAsync(p => p.OrderId == order && p.Status == PaymentStatus.Failed, Token)));
        Assert.Equal(1, await fixture.Read(db => db.Payments.CountAsync(p => p.OrderId == order && p.Status == PaymentStatus.Succeeded, Token)));
        Assert.Equal(1, await fixture.Read(db => db.Payments.CountAsync(p => p.OrderId == contested, Token)));

        async Task<bool> TryPayment(int attempt, PaymentMethod method)
        {
            try
            {
                await PaymentWrite(contested, attempt, PaymentStatus.Succeeded, method);
                return true;
            }
            catch (DbUpdateException error)
            {
                SqlConstraint(error, "IX_Payments_OrderId_Succeeded", 2601);
                return false;
            }
        }
    }

    [WalletSqlFact]
    public async Task ExistingOrderServiceSupportsMockSuccessFailureReplayAndFreeClaim()
    {
        var user = await fixture.Account();
        var paidGame = await GameFixture(100_000);
        var failedGame = await GameFixture(50_000);
        var freeGame = await GameFixture(0);
        var first = await Checkout(s => s.CreateAsync(user, paidGame, Token));
        Assert.True(first.Created);
        var repeat = await Checkout(s => s.CreateAsync(user, paidGame, Token));
        Assert.False(repeat.Created);
        Assert.Equal(first.Order.Id, repeat.Order.Id);
        var success = await Checkout(s => s.CompleteMockPaymentAsync(user, first.Order.Id, MockPaymentOutcome.Success, Token));
        Assert.Equal(PaymentStatus.Succeeded, success.PaymentStatus);
        Assert.Equal(success, await Checkout(s => s.CompleteMockPaymentAsync(user, first.Order.Id, MockPaymentOutcome.Success, Token)));
        var failed = await Checkout(s => s.CreateAsync(user, failedGame, Token));
        var failure = await Checkout(s => s.CompleteMockPaymentAsync(user, failed.Order.Id, MockPaymentOutcome.Failure, Token));
        Assert.Equal(PaymentStatus.Failed, failure.PaymentStatus);
        Assert.Equal(failure, await Checkout(s => s.CompleteMockPaymentAsync(user, failed.Order.Id, MockPaymentOutcome.Failure, Token)));
        var free = await Checkout(s => s.CreateAsync(user, freeGame, Token));
        Assert.Equal(OrderStatus.Paid, free.Order.Status);
        Assert.True(free.Order.OwnershipGranted);
        await fixture.Read(async db =>
        {
            var owned = await db.UserLibraries.Where(l => l.UserId == user).Select(l => l.GameId).ToArrayAsync(Token);
            Assert.Equal(2, owned.Length);
            Assert.Contains(paidGame, owned);
            Assert.Contains(freeGame, owned);
            Assert.DoesNotContain(failedGame, owned);
            Assert.True(await db.Payments.AnyAsync(p => p.OrderId == first.Order.Id && p.Method == PaymentMethod.Mock && p.Status == PaymentStatus.Succeeded, Token));
            Assert.True(await db.Payments.AnyAsync(p => p.OrderId == failed.Order.Id && p.Method == PaymentMethod.Mock && p.Status == PaymentStatus.Failed, Token));
            Assert.False(await db.Payments.AnyAsync(p => p.OrderId == free.Order.Id, Token));
            return true;
        });
    }

    private Task<T> Checkout<T>(Func<OrderService, Task<T>> action) =>
        fixture.Read(db => action(new OrderService(db, new CheckoutAvailability(true))));

    private async Task<Guid> GameFixture(decimal price) => await fixture.Read(async db =>
    {
        var slug = fixture.Prefix + Guid.NewGuid().ToString("N");
        var game = new Game { Slug = slug, Title = slug, Description = "Gate D SQL test game", Price = price, Status = GameStatus.Published };
        db.Games.Add(game);
        await db.SaveChangesAsync(Token);
        return game.Id;
    });

    private Task<Guid> NewOrder(Guid user, decimal amount) => fixture.Read(async db =>
    {
        var order = new Order { UserId = user, TotalAmount = amount };
        order.OrderCode = $"WD-{order.Id:N}";
        db.Orders.Add(order);
        await db.SaveChangesAsync(Token);
        return order.Id;
    });

    private Task<int> PaymentWrite(Guid order, int attempt, PaymentStatus status, PaymentMethod method) =>
        fixture.Read(async db =>
        {
            db.Payments.Add(NewPayment(order, 10_000, attempt, status, method));
            return await db.SaveChangesAsync(Token);
        });

    private Payment NewPayment(Guid order, decimal amount, int attempt, PaymentStatus status, PaymentMethod method) => new()
    {
        OrderId = order, Amount = amount, AttemptNumber = attempt, Status = status, Method = method,
        IdempotencyKey = fixture.Prefix + Guid.NewGuid().ToString("N"), CompletedAt = fixture.Now
    };

    private async Task<string> ObserveBlockedWalletRequest(int blocker)
    {
        var end = DateTime.UtcNow.AddSeconds(4);
        var applicationName = $"GDP.Wallet.GateD.{fixture.RunId:N}";
        while (DateTime.UtcNow < end)
        {
            var waitType = await fixture.Read(db => db.Database.SqlQuery<string>($"""
                SELECT TOP (1) r.wait_type AS [Value] FROM sys.dm_exec_requests r
                JOIN sys.dm_exec_sessions s ON s.session_id=r.session_id
                WHERE r.database_id=44 AND r.blocking_session_id={blocker} AND s.program_name={applicationName}
                  AND r.wait_type LIKE 'LCK[_]M[_]%'
                """).FirstOrDefaultAsync(Token));
            if (waitType is not null) return waitType;
            await Task.Delay(TimeSpan.FromMilliseconds(40), Token);
        }
        throw new TimeoutException("Wallet debit contention did not produce the expected SQL lock wait.");
    }

    private async Task<WalletBalanceChange?> Debit(Guid user, Guid wallet, Guid order, decimal amount,
        bool commit = true, Func<int, Task>? afterBalanceWrite = null)
    {
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var writer = scope.ServiceProvider.GetRequiredService<IWalletBalanceWriter>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, Token);
        try
        {
            var result = await writer.DebitAsync(db, wallet, user, amount, fixture.Now, Token);
            if (afterBalanceWrite is not null)
                await afterBalanceWrite(((SqlConnection)db.Database.GetDbConnection()).ServerProcessId);
            // This payment and receipt are fixture references for the ledger FKs. No checkout path is invoked.
            var payment = NewPayment(order, amount, 1, PaymentStatus.Succeeded, PaymentMethod.VnPay);
            var receipt = FixtureDebitReceipt(user, payment.Id);
            db.Payments.Add(payment);
            db.WalletOperations.Add(receipt);
            db.WalletTransactions.Add(new WalletTransaction(wallet, receipt.Id, WalletTransactionType.PurchaseDebit,
                amount, result.Before, result.After, result.Sequence, null, payment.Id, result.UpdatedAtUtc));
            await db.SaveChangesAsync(Token);
            if (commit) await transaction.CommitAsync(Token);
            else await transaction.RollbackAsync(Token);
            return result;
        }
        catch (GameDistributionPlatform.Application.Exceptions.WalletException e) when (e.Code == "insufficient_funds")
        {
            return null;
        }
    }

    private WalletOperation FixtureDebitReceipt(Guid actor, Guid reference) => new(actor, WalletOperationType.WalletCheckout,
        Guid.NewGuid(), System.Security.Cryptography.SHA256.HashData(reference.ToByteArray()), 1, reference,
        "fixture_debit", 200, 1, fixture.Now);

    private async Task Rollback(Func<AppDbContext, Task> action)
    {
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, Token);
        await action(db);
        await tx.RollbackAsync(Token);
    }

    private static void SqlConstraint(Exception failure, string constraint, int number)
    {
        var sql = Assert.IsType<SqlException>(failure.GetBaseException());
        Assert.Equal(number, sql.Number);
        Assert.Contains(constraint, sql.Message, StringComparison.Ordinal);
    }
}
