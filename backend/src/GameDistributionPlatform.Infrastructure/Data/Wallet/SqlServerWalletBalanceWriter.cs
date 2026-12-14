using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Infrastructure.Data.Wallets;

public interface IWalletBalanceWriter
{
    Task<WalletBalanceChange> CreditAsync(AppDbContext db, Guid walletId, Guid userId, decimal amount,
        decimal maximumBalance, DateTime nowUtc, CancellationToken cancellationToken);

    Task<WalletBalanceChange> DebitAsync(AppDbContext db, Guid walletId, Guid userId, decimal amount,
        DateTime nowUtc, CancellationToken cancellationToken);
}

public sealed record WalletBalanceChange(decimal Before, decimal After, long Sequence, DateTime UpdatedAtUtc);

public sealed class SqlServerWalletBalanceWriter : IWalletBalanceWriter
{
    private const string Credit = """
        UPDATE [dbo].[Wallets]
        SET [Balance] = [Balance] + @amount, [LastSequence] = [LastSequence] + 1, [UpdatedAtUtc] = @now
        OUTPUT DELETED.[Balance], INSERTED.[Balance], INSERTED.[LastSequence], INSERTED.[UpdatedAtUtc]
        WHERE [Id] = @walletId AND [UserId] = @userId AND [Status] = @active AND [Currency] = 'VND'
          AND @amount > 0 AND [Balance] <= @maximumBalance - @amount AND [LastSequence] < 9223372036854775807;
        """;
    private const string Debit = """
        UPDATE [dbo].[Wallets]
        SET [Balance] = [Balance] - @amount, [LastSequence] = [LastSequence] + 1, [UpdatedAtUtc] = @now
        OUTPUT DELETED.[Balance], INSERTED.[Balance], INSERTED.[LastSequence], INSERTED.[UpdatedAtUtc]
        WHERE [Id] = @walletId AND [UserId] = @userId AND [Status] = @active AND [Currency] = 'VND'
          AND @amount > 0 AND [Balance] >= @amount AND [LastSequence] < 9223372036854775807;
        """;

    public Task<WalletBalanceChange> CreditAsync(AppDbContext db, Guid walletId, Guid userId, decimal amount,
        decimal maximumBalance, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (maximumBalance <= 0 || maximumBalance > Wallet.MaximumAmount || decimal.Round(maximumBalance, 2) != maximumBalance)
            throw new ArgumentOutOfRangeException(nameof(maximumBalance));
        return ApplyAsync(db, walletId, userId, amount, maximumBalance, nowUtc, cancellationToken);
    }

    public Task<WalletBalanceChange> DebitAsync(AppDbContext db, Guid walletId, Guid userId, decimal amount,
        DateTime nowUtc, CancellationToken cancellationToken) =>
        ApplyAsync(db, walletId, userId, amount, null, nowUtc, cancellationToken);

    private static async Task<WalletBalanceChange> ApplyAsync(AppDbContext db, Guid walletId, Guid userId,
        decimal amount, decimal? maximumBalance, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (amount <= 0 || amount > Wallet.MaximumAmount || decimal.Round(amount, 2) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount));

        if (!db.Database.IsSqlServer() || db.Database.GetDbConnection() is not SqlConnection connection ||
            db.Database.CurrentTransaction?.GetDbTransaction() is not SqlTransaction transaction ||
            transaction.Connection != connection || transaction.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("Wallet balance writes require the caller's SQL Server serializable transaction.");

        if (db.ChangeTracker.Entries<Wallet>().Any(entry => entry.Entity.Id == walletId))
            throw new InvalidOperationException("Wallet must not be tracked during an atomic balance write.");

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandTimeout = db.Database.GetCommandTimeout() ?? command.CommandTimeout;
        command.CommandText = maximumBalance.HasValue ? Credit : Debit;
        command.Parameters.Add(new SqlParameter("@walletId", SqlDbType.UniqueIdentifier) { Value = walletId });
        command.Parameters.Add(new SqlParameter("@userId", SqlDbType.UniqueIdentifier) { Value = userId });
        command.Parameters.Add(new SqlParameter("@active", SqlDbType.Int) { Value = (int)WalletStatus.Active });
        command.Parameters.Add(new SqlParameter("@now", SqlDbType.DateTime2) { Value = nowUtc });
        command.Parameters.Add(Money("@amount", amount));
        if (maximumBalance is { } limit) command.Parameters.Add(Money("@maximumBalance", limit));

        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                var change = new WalletBalanceChange(reader.GetDecimal(0), reader.GetDecimal(1), reader.GetInt64(2),
                    DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc));
                if (await reader.ReadAsync(cancellationToken))
                    throw new InvalidOperationException("A wallet balance write returned more than one row.");
                return change;
            }
        }

        var wallet = await db.Wallets.AsNoTracking().Where(row => row.Id == walletId && row.UserId == userId)
            .Select(row => new { row.Currency, row.Balance, row.Status, row.LastSequence })
            .SingleOrDefaultAsync(cancellationToken);
        if (wallet is null)
            throw WalletException.NotFound("wallet_not_found", "Wallet was not found.");
        if (wallet.Status != WalletStatus.Active)
            throw WalletException.Conflict("wallet_frozen", "Wallet is not active.");
        if (wallet.Currency != Wallet.Vnd || wallet.LastSequence == long.MaxValue)
            throw new InvalidOperationException("Wallet currency or sequence invariant failed.");
        if (maximumBalance is { } max && wallet.Balance > max - amount)
            throw WalletException.Conflict("wallet_balance_limit", "This credit would exceed the wallet balance limit.");
        if (maximumBalance is null && wallet.Balance < amount)
            throw WalletException.Conflict("insufficient_funds", "Wallet balance is insufficient.");

        throw new InvalidOperationException("The wallet balance write failed its predicate unexpectedly.");
    }

    private static SqlParameter Money(string name, decimal amount) =>
        new(name, SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = amount };
}
