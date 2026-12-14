using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

internal sealed class CheckoutSqlTrace
{
    internal CheckoutSqlTrace()
    {
        Commands = new CheckoutCommands(this);
        Transactions = new CheckoutTransactions(this);
    }

    public CheckoutCommands Commands { get; }
    public CheckoutTransactions Transactions { get; }
    public Evidence? Current { get; private set; }
    public Race? PendingRace { get; private set; }
    public bool FailNextReceiptRead { get; set; }
    public bool ReceiptReadFailed { get; private set; }
    public DbContext? RecoveryContext { get; private set; }

    public Evidence Watch(Guid owner, Guid order, decimal balanceAfterDebit, long sequenceAfterDebit,
        string? fault = null, CancellationTokenSource? cancellation = null) =>
        Current = new Evidence(owner, order, balanceAfterDebit, sequenceAfterDebit, fault, cancellation);

    public Race StartRace() => PendingRace = new Race();

    public void Clear()
    {
        Current = null;
        PendingRace = null;
        FailNextReceiptRead = false;
        ReceiptReadFailed = false;
        RecoveryContext = null;
    }

    internal sealed class Evidence(Guid owner, Guid order, decimal balance, long sequence, string? fault,
        CancellationTokenSource? cancellation)
    {
        public Guid Owner { get; } = owner;
        public Guid Order { get; } = order;
        public decimal Balance { get; } = balance;
        public long Sequence { get; } = sequence;
        public string? Fault { get; } = fault;
        public CancellationTokenSource? Cancellation { get; } = cancellation;
        public DbTransaction? Transaction { get; set; }
        public Func<SqlTransaction, CancellationToken, Task>? BeforeCommit { get; set; }
        public bool Committed { get; set; }
        public bool Fired { get; set; }
        public HashSet<string> Tables { get; } = [];
    }

    internal sealed class Race
    {
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ConcurrentDictionary<int, DbTransaction> Sessions { get; } = new();

        public async Task Arrive(SqlConnection connection, DbTransaction transaction, CancellationToken token)
        {
            if (Sessions.TryAdd(connection.ServerProcessId, transaction) && Sessions.Count == 2) ready.TrySetResult();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(6), token);
        }
    }

    internal sealed class CheckoutCommands(CheckoutSqlTrace trace) : DbCommandInterceptor
    {
        private static readonly (string Name, string Sql)[] Writes =
        [
            ("ledger", "INSERT INTO [dbo].[WalletTransactions]"), ("payment", "INSERT INTO [Payments]"),
            ("order", "UPDATE [Orders]"), ("library", "INSERT INTO [UserLibraries]"),
            ("receipt", "INSERT INTO [dbo].[WalletOperations]")
        ];

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (trace.PendingRace is { } race && command.CommandText.Contains("[AspNetUsers] WITH (UPDLOCK, HOLDLOCK)",
                    StringComparison.Ordinal))
                await race.Arrive(Assert.IsType<SqlConnection>(command.Connection), Assert.IsType<SqlTransaction>(command.Transaction),
                    cancellationToken);

            if (trace.FailNextReceiptRead && command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.Ordinal) &&
                command.CommandText.Contains("[WalletOperations]", StringComparison.Ordinal))
            {
                trace.FailNextReceiptRead = false;
                trace.ReceiptReadFailed = true;
                trace.RecoveryContext = eventData.Context;
                throw new TimeoutException("Gate 13.7A injected receipt verification unavailability.");
            }

            await BeforeWrite(command, eventData.Context, cancellationToken);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await BeforeWrite(command, eventData.Context, cancellationToken);
            return result;
        }

        private async Task BeforeWrite(DbCommand command, DbContext? context, CancellationToken token)
        {
            if (trace.Current is not { } evidence || !Writes.Any(write => command.CommandText.Contains(write.Sql,
                    StringComparison.Ordinal))) return;

            var actual = Assert.IsType<SqlTransaction>(command.Transaction);
            Assert.Same(actual, context!.Database.CurrentTransaction?.GetDbTransaction());
            Assert.Same(actual.Connection, context.Database.GetDbConnection());
            Assert.Same(actual.Connection, command.Connection);
            Assert.Equal(IsolationLevel.Serializable, actual.IsolationLevel);
            Assert.False(context.Database.CreateExecutionStrategy().RetriesOnFailure);
            Assert.False(new SqlConnectionStringBuilder(actual.Connection!.ConnectionString).MultipleActiveResultSets);
            Assert.True(context.Database.CurrentTransaction!.SupportsSavepoints);
            if (evidence.Transaction is not null)
            {
                Assert.Same(evidence.Transaction, actual);
                return;
            }
            evidence.Transaction = actual;

            // Observe the production ADO.NET debit before EF writes, on EF's exact transaction.
            await using var probe = WalletSqlBaseline.Command(actual.Connection!,
                "SELECT Balance,LastSequence,@@TRANCOUNT FROM dbo.Wallets WHERE UserId=@owner AND Currency='VND';", actual);
            probe.Parameters.AddWithValue("@owner", evidence.Owner);
            await using var row = await probe.ExecuteReaderAsync(token);
            Assert.True(await row.ReadAsync(token));
            Assert.Equal(evidence.Balance, row.GetDecimal(0));
            Assert.Equal(evidence.Sequence, row.GetInt64(1));
            Assert.Equal(1, row.GetInt32(2));
            if (evidence.Fault == "debit") Fail(evidence);
            if (evidence.Fault == "cancellation")
            {
                evidence.Fired = true;
                evidence.Cancellation!.Cancel();
                token.ThrowIfCancellationRequested();
                throw new OperationCanceledException(evidence.Cancellation.Token);
            }
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (trace.Current is not { } evidence) return result;
            var completed = Completed(command, evidence);
            if (completed)
            {
                await result.DisposeAsync();
                await FailAfterWrite(command, evidence, cancellationToken);
            }
            return result;
        }

        public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            int result, CancellationToken cancellationToken = default)
        {
            if (trace.Current is { } evidence && Completed(command, evidence))
                await FailAfterWrite(command, evidence, cancellationToken);
            return result;
        }

        private static bool Completed(DbCommand command, Evidence evidence)
        {
            var matched = Writes.Where(write => command.CommandText.Contains(write.Sql, StringComparison.Ordinal))
                .Select(write => write.Name).ToArray();
            evidence.Tables.UnionWith(matched);
            return matched.Contains(evidence.Fault) || evidence.Fault == "unique" && matched.Contains("payment");
        }

        private static async Task FailAfterWrite(DbCommand command, Evidence evidence, CancellationToken token)
        {
            if (evidence.Fault == "unique")
            {
                var transaction = Assert.IsType<SqlTransaction>(command.Transaction);
                await using var duplicate = WalletSqlBaseline.Command(transaction.Connection!, """
                    INSERT INTO dbo.Payments (Id,OrderId,Amount,Currency,Status,Method,AttemptNumber,IdempotencyKey,CreatedAt,CompletedAt)
                    SELECT NEWID(),OrderId,Amount,Currency,Status,Method,AttemptNumber+1,CONVERT(varchar(36),NEWID()),CreatedAt,CompletedAt
                    FROM dbo.Payments WHERE OrderId=@id AND Status=1;
                    """, transaction);
                duplicate.Parameters.AddWithValue("@id", evidence.Order);
                evidence.Fired = true;
                await duplicate.ExecuteNonQueryAsync(token);
                throw new InvalidOperationException("Expected filtered-index rejection.");
            }
            Fail(evidence);
        }

        private static void Fail(Evidence evidence)
        {
            evidence.Fired = true;
            throw new InvalidOperationException("Gate 13.7A injected a fault after " + evidence.Fault + ".");
        }
    }

    internal sealed class CheckoutTransactions(CheckoutSqlTrace trace) : DbTransactionInterceptor
    {
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (trace.Current is { BeforeCommit: { } signal } evidence && ReferenceEquals(evidence.Transaction, transaction))
                await signal(Assert.IsType<SqlTransaction>(transaction), cancellationToken);
            return result;
        }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (trace.Current is { } evidence && ReferenceEquals(evidence.Transaction, transaction)) evidence.Committed = true;
            return base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
        }
    }
}
