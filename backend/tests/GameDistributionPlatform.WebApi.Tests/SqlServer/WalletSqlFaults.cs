using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

internal sealed class WalletSqlFaults
{
    public CommandFault Writes { get; } = new();
    public CommitFault Commit { get; } = new();

    internal sealed class CommandFault : DbCommandInterceptor
    {
        private string? statement;
        public bool Fired { get; private set; }

        public void Reset() => Volatile.Write(ref statement, null);

        public void Arm(string statementText)
        {
            Fired = false;
            Volatile.Write(ref statement, statementText);
        }

        private void Trip(DbCommand command)
        {
            var expected = Volatile.Read(ref statement);
            if (expected is not null && command.CommandText.Contains(expected, StringComparison.Ordinal) &&
                Interlocked.CompareExchange(ref statement, null, expected) == expected)
            {
                Fired = true;
                throw new InvalidOperationException("Gate D injected a SQL write failure.");
            }
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Trip(command);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Trip(command);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    internal sealed class CommitFault : DbTransactionInterceptor
    {
        public bool AfterCommit { get; private set; }
        public bool BeforeCommit { get; private set; }
        public DbContext? Interrupted { get; private set; }
        private Action? afterAcknowledgementLost;

        public void Arm(bool afterCommit, Action? onAcknowledgementLost = null)
        {
            Interrupted = null;
            AfterCommit = afterCommit;
            BeforeCommit = !afterCommit;
            afterAcknowledgementLost = onAcknowledgementLost;
        }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (AfterCommit)
            {
                AfterCommit = false;
                Interrupted = eventData.Context;
                var callback = afterAcknowledgementLost;
                afterAcknowledgementLost = null;
                callback?.Invoke();
                throw new TimeoutException("Gate D interrupted acknowledgement after the SQL commit.");
            }
            return base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
        }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (BeforeCommit)
            {
                BeforeCommit = false;
                Interrupted = eventData.Context;
                throw new OperationCanceledException("Gate D interrupted the commit before SQL execution.");
            }
            return base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
        }
    }
}
