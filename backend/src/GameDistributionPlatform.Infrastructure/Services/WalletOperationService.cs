using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class WalletOperationService(AppDbContext db, IServiceScopeFactory scopes, IWalletDatabaseGuard guard)
    : IWalletOperationReader
{
    private const int ReceiptVersion = 1;
    internal const string CheckoutPaid = "wallet_checkout_paid";
    internal const string DemoTopupCredited = "demo_topup_credited";

    public async Task<WalletOperationReceipt> GetAsync(Guid actorId, WalletOperationType operation, Guid key,
        CancellationToken cancellationToken)
    {
        await guard.VerifyAsync(db, cancellationToken);
        var record = await FindAsync(db, actorId, operation, key, forWrite: false, cancellationToken)
            ?? throw WalletException.NotFound("wallet_operation_not_found", "Wallet operation was not found.");
        return await ReadReceiptAsync(db, record, cancellationToken);
    }

    internal Task<WalletOperationReceipt> ExecuteAsync(Guid actorId, WalletOperationType operation, Guid key,
        byte[] fingerprint, Guid? ownerId, Func<CancellationToken, Task<WalletOperationReceipt>> write,
        CancellationToken cancellationToken) =>
        ExecuteAsync(actorId, operation, key, fingerprint, ownerId, write, ReadReceiptAsync,
            guard.VerifyAsync, cancellationToken);

    public async Task<WalletCheckoutReceipt> GetCheckoutAsync(Guid actorId, Guid key, CancellationToken cancellationToken)
    {
        await guard.VerifyCheckoutAsync(db, cancellationToken);
        var record = await FindAsync(db, actorId, WalletOperationType.WalletCheckout, key, false, cancellationToken)
            ?? throw WalletException.NotFound("wallet_operation_not_found", "Wallet operation was not found.");
        return await ReadCheckoutReceiptAsync(db, record, cancellationToken);
    }

    internal Task<WalletCheckoutReceipt> ExecuteCheckoutAsync(Guid actorId, Guid key, byte[] fingerprint,
        Func<CancellationToken, Task<WalletCheckoutReceipt>> write, CancellationToken cancellationToken) =>
        ExecuteAsync(actorId, WalletOperationType.WalletCheckout, key, fingerprint, null, write,
            ReadCheckoutReceiptAsync, guard.VerifyCheckoutAsync, cancellationToken);

    private async Task<T> ExecuteAsync<T>(Guid actorId, WalletOperationType operation, Guid key, byte[] fingerprint,
        Guid? ownerId, Func<CancellationToken, Task<T>> write,
        Func<AppDbContext, WalletOperation, CancellationToken, Task<T>> read,
        Func<AppDbContext, CancellationToken, Task> verify, CancellationToken cancellationToken)
    {
        WalletRequestFingerprint.ParseKey(key.ToString("D"));
        await verify(db, cancellationToken);
        var commitAttempted = false;
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (operation == WalletOperationType.ReviewTopup)
                await EnsureAdminAsync(actorId, cancellationToken);

            await LockAccountsAsync(actorId, ownerId, cancellationToken);
            var previous = await FindAsync(db, actorId, operation, key, forWrite: true, cancellationToken);
            if (previous is not null)
            {
                MatchFingerprint(previous, fingerprint);
                return await read(db, previous, cancellationToken);
            }

            var receipt = await write(cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            commitAttempted = true;
            await transaction.CommitAsync(cancellationToken);
            return receipt;
        }
        catch (Exception) when (commitAttempted)
        {
            // Commit may have succeeded. The original context cannot be reused for verification.
            await db.DisposeAsync();
            return await VerifyCommitAsync(actorId, operation, key, fingerprint, read, verify);
        }
        catch (Exception error) when (error.GetBaseException() is SqlException { Number: 1205 or 1222 or 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            throw WalletException.Conflict("wallet_operation_conflict", "Check the operation and retry using the same key.");
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    internal static WalletOperation Complete(Guid actorId, WalletOperationType operation, Guid key, byte[] fingerprint,
        Guid resourceId, int status, string outcome, DateTime nowUtc) =>
        new(actorId, operation, key, fingerprint, WalletRequestFingerprint.Version, resourceId,
            outcome, status, ReceiptVersion, nowUtc);

    internal static WalletOperationReceipt ToReceipt(WalletOperation operation, WalletTopupRequest topup) =>
        new(operation.Id, operation.HttpStatus, operation.OutcomeCode, WalletService.Utc(operation.CompletedAtUtc),
            WalletService.ToTopupResponse(topup, asCreated: operation.Operation == WalletOperationType.CreateTopup &&
                operation.OutcomeCode != DemoTopupCredited));

    private async Task<T> VerifyCommitAsync<T>(Guid actorId, WalletOperationType operation, Guid key, byte[] fingerprint,
        Func<AppDbContext, WalletOperation, CancellationToken, Task<T>> read,
        Func<AppDbContext, CancellationToken, Task> verify)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token = deadline.Token;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var fresh = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Use the original request's pinned target even if configuration has reloaded.
            await verify(fresh, token);
            var record = await FindAsync(fresh, actorId, operation, key, forWrite: false, token);
            if (record is null) throw WalletException.UnknownOutcome();

            MatchFingerprint(record, fingerprint);
            return await read(fresh, record, token);
        }
        catch (Exception error) when (error is DbException or OperationCanceledException or TimeoutException or InvalidOperationException ||
                                      error is WalletException { Status: 503, Code: "wallet_not_ready" })
        {
            // An unavailable verification path leaves the outcome unresolved.
            throw WalletException.UnknownOutcome();
        }
    }

    private async Task EnsureAdminAsync(Guid actorId, CancellationToken token)
    {
        var role = await db.Roles.AsNoTracking().Where(row => row.NormalizedName == "ADMIN")
            .Select(row => (Guid?)row.Id).SingleOrDefaultAsync(token);
        if (role is null || !await db.UserRoles.AsNoTracking().AnyAsync(
            row => row.UserId == actorId && row.RoleId == role, token))
            throw WalletException.Forbidden("wallet_admin_required", "Current Admin authorization is required.");
    }

    private async Task LockAccountsAsync(Guid actorId, Guid? ownerId, CancellationToken token)
    {
        var accounts = ownerId is { } owner && owner != actorId
            ? new[] { actorId, owner }.Order().ToArray()
            : [actorId];

        foreach (var id in accounts)
        {
            var active = await CheckoutAccountLock.IsActiveAsync(db, id, token);
            if (!active && id == actorId)
                throw new WalletException(401, "wallet_account_inactive", "User account is inactive or unavailable.");
            if (!active)
                throw WalletException.Conflict("wallet_owner_inactive", "The wallet owner is inactive.");
        }
    }

    private static Task<WalletOperation?> FindAsync(AppDbContext context, Guid actorId, WalletOperationType operation,
        Guid key, bool forWrite, CancellationToken token)
    {
        var rows = forWrite && context.Database.IsSqlServer()
            ? context.WalletOperations.FromSqlInterpolated($"""
                SELECT * FROM [dbo].[WalletOperations] WITH (UPDLOCK, HOLDLOCK)
                WHERE [ActorUserId] = {actorId} AND [Operation] = {(int)operation} AND [IdempotencyKey] = {key}
                """)
            : context.WalletOperations.Where(row =>
                row.ActorUserId == actorId && row.Operation == operation && row.IdempotencyKey == key);
        return rows.AsNoTracking().SingleOrDefaultAsync(token);
    }

    private static void MatchFingerprint(WalletOperation operation, byte[] fingerprint)
    {
        if (operation.FingerprintVersion != WalletRequestFingerprint.Version ||
            !CryptographicOperations.FixedTimeEquals(operation.RequestHash, fingerprint))
            throw WalletException.Conflict("idempotency_key_reused", "This key was used with another request.");
    }

    private static async Task<WalletOperationReceipt> ReadReceiptAsync(AppDbContext context, WalletOperation operation,
        CancellationToken token)
    {
        if (operation.ReceiptVersion != ReceiptVersion ||
            operation.Operation is not (WalletOperationType.CreateTopup or WalletOperationType.ReviewTopup))
            throw WalletException.Unavailable();

        var topup = await context.WalletTopupRequests.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == operation.ResourceId, token)
            ?? throw WalletException.Unavailable();
        return ToReceipt(operation, topup);
    }

    internal static WalletCheckoutReceipt ToCheckoutReceipt(WalletOperation operation, Guid orderId, Guid paymentId,
        Guid transactionId, decimal amount, string currency, decimal balanceAfter, Guid gameId) =>
        new(operation.Id, orderId, paymentId, transactionId, WalletMoneyPolicy.Format(amount), currency,
            WalletMoneyPolicy.Format(balanceAfter), OrderStatus.Paid, PaymentStatus.Succeeded, gameId,
            WalletService.Utc(operation.CompletedAtUtc));

    private static async Task<WalletCheckoutReceipt> ReadCheckoutReceiptAsync(AppDbContext context,
        WalletOperation operation, CancellationToken token)
    {
        if (operation.ReceiptVersion != ReceiptVersion || operation.Operation != WalletOperationType.WalletCheckout ||
            operation.HttpStatus != 200 || operation.OutcomeCode != CheckoutPaid)
            throw WalletException.Unavailable();

        // The ledger and payment retain the original result even after later wallet balance changes.
        var result = await (from ledger in context.WalletTransactions.AsNoTracking()
                            join payment in context.Payments.AsNoTracking() on ledger.PaymentId equals (Guid?)payment.Id
                            join order in context.Orders.AsNoTracking() on payment.OrderId equals order.Id
                            join item in context.OrderItems.AsNoTracking() on order.Id equals item.OrderId
                            where ledger.WalletOperationId == operation.Id && payment.Id == operation.ResourceId &&
                                order.UserId == operation.ActorUserId && ledger.Type == WalletTransactionType.PurchaseDebit &&
                                payment.Method == PaymentMethod.Wallet && payment.Status == PaymentStatus.Succeeded
                            select new { order.Id, PaymentId = payment.Id, TransactionId = ledger.Id,
                                payment.Amount, payment.Currency, ledger.BalanceAfter, item.GameId }).SingleOrDefaultAsync(token)
            ?? throw WalletException.Unavailable();
        return ToCheckoutReceipt(operation, result.Id, result.PaymentId, result.TransactionId, result.Amount,
            result.Currency, result.BalanceAfter, result.GameId);
    }
}
