using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class WalletTopupService(AppDbContext db, WalletOperationService operations, IWalletBalanceWriter balanceWriter,
    WalletOptions options, TimeProvider clock, IWalletDatabaseGuard guard,
    IAdminNotificationDispatcher? adminNotifications = null) : IWalletTopupService
{
    private static readonly Guid DemoReviewerId = Guid.Parse("8e9ed1de-4448-4c8e-b108-535c302ae46d");
    private const string DemoReviewerName = "GameDistributionPlatform.Wallet.Demo.System";

    public async Task<WalletOperationReceipt> CreateAsync(Guid userId, Guid key, CreateWalletTopupRequest request,
        CancellationToken cancellationToken)
    {
        var amount = WalletMoneyPolicy.ParseTopup(request.Amount, request.Currency);
        var limits = options.GetApprovedLimits();
        var fingerprint = WalletRequestFingerprint.CreateTopup(amount);
        var created = false;
        var receipt = await operations.ExecuteAsync(userId, WalletOperationType.CreateTopup, key, fingerprint,
            ownerId: null, async token =>
            {
                WalletMoneyPolicy.CheckTopupLimits(amount, limits);
                var existing = await db.Wallets.AsNoTracking().Where(row => row.UserId == userId && row.Currency == Wallet.Vnd)
                    .Select(row => new { row.Id, row.Status }).SingleOrDefaultAsync(token);
                if (existing is not null) EnsureActive(existing.Status);

                var now = clock.GetUtcNow().UtcDateTime;
                var walletId = existing?.Id ?? AddWallet(userId, now);
                var topup = new WalletTopupRequest(walletId, amount, now);
                var operationReceipt = WalletOperationService.Complete(userId, WalletOperationType.CreateTopup, key, fingerprint,
                    topup.Id, 201, "topup_created", now);
                db.WalletTopupRequests.Add(topup);
                db.WalletOperations.Add(operationReceipt);
                created = true;
                return WalletOperationService.ToReceipt(operationReceipt, topup);
            }, cancellationToken);

        if (created && receipt.OutcomeCode == "topup_created" && adminNotifications is not null)
        {
            await adminNotifications.NotifyWalletTopupCreatedAsync(
                userId, receipt.Topup.Id, amount, Wallet.Vnd, receipt.CompletedAtUtc, cancellationToken);
        }

        return receipt;
    }

    public Task<WalletOperationReceipt> CreateDemoAsync(Guid userId, Guid key, CreateWalletTopupRequest request,
        CancellationToken cancellationToken)
    {
        var amount = WalletMoneyPolicy.ParseTopup(request.Amount, request.Currency);
        var limits = options.GetApprovedLimits();
        var fingerprint = WalletRequestFingerprint.DemoTopup(amount);
        return operations.ExecuteAsync(userId, WalletOperationType.CreateTopup, key, fingerprint,
            ownerId: null, async token =>
            {
                WalletMoneyPolicy.CheckTopupLimits(amount, limits);
                var now = clock.GetUtcNow().UtcDateTime;
                var wallet = await db.Wallets.AsNoTracking()
                    .SingleOrDefaultAsync(row => row.UserId == userId && row.Currency == Wallet.Vnd, token);
                if (wallet is not null) EnsureActive(wallet.Status);
                await EnsureDemoReviewerAsync(now, token);

                if (wallet is null)
                {
                    wallet = new Wallet(userId, now);
                    db.Wallets.Add(wallet);
                    await db.SaveChangesAsync(token);
                    db.Entry(wallet).State = EntityState.Detached;
                }

                var topup = new WalletTopupRequest(wallet.Id, amount, now);
                topup.Approve(DemoReviewerId, now);
                var requestReceipt = WalletOperationService.Complete(userId, WalletOperationType.CreateTopup, key, fingerprint,
                    topup.Id, 200, WalletOperationService.DemoTopupCredited, now);
                // The separate system decision explains the Credit without impersonating a human reviewer.
                var decision = WalletOperationService.Complete(DemoReviewerId, WalletOperationType.ReviewTopup, topup.Id,
                    WalletRequestFingerprint.ReviewTopup(topup.Id, approved: true, reason: null), topup.Id, 200,
                    "demo_topup_auto_approved", now);
                db.WalletTopupRequests.Add(topup);
                db.WalletOperations.AddRange(requestReceipt, decision);
                await PostCreditAsync(wallet, topup, decision, limits, now, token);
                return WalletOperationService.ToReceipt(requestReceipt, topup);
            }, cancellationToken);
    }

    private async Task EnsureDemoReviewerAsync(DateTime now, CancellationToken token)
    {
        // This key-range lock serializes creation of the shared audit identity across different buyers.
        var candidates = db.Database.IsSqlServer()
            ? db.Users.FromSqlInterpolated($"SELECT * FROM [dbo].[AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {DemoReviewerId}")
            : db.Users.Where(row => row.Id == DemoReviewerId);
        var reviewer = await candidates.AsNoTracking().SingleOrDefaultAsync(token);
        if (reviewer is null)
        {
            db.Users.Add(new ApplicationUser
            {
                Id = DemoReviewerId, UserName = DemoReviewerName, NormalizedUserName = DemoReviewerName.ToUpperInvariant(),
                DisplayName = "Wallet Demo System", IsActive = false, CreatedAt = now,
            });
            return;
        }

        if (reviewer.UserName != DemoReviewerName || reviewer.IsActive || reviewer.Email is not null ||
            reviewer.PasswordHash is not null || await db.UserRoles.AnyAsync(role => role.UserId == DemoReviewerId, token))
            throw WalletException.Unavailable();
    }

    public async Task<WalletOperationReceipt> ReviewAsync(Guid adminId, Guid id, Guid key, ReviewWalletTopupRequest request,
        CancellationToken cancellationToken)
    {
        WalletService.ValidateTopupId(id);
        var reason = WalletRequestFingerprint.NormalizeReview(request.Decision, request.RejectionReason);
        var approve = request.Decision == "approve";
        var limits = options.GetApprovedLimits();
        var fingerprint = WalletRequestFingerprint.ReviewTopup(id, approve, reason);
        await guard.VerifyAsync(db, cancellationToken);
        // Ownership is immutable. Read the owner ID before taking account locks in a stable order.
        var ownerId = await (from topup in db.WalletTopupRequests.AsNoTracking()
                             join wallet in db.Wallets.AsNoTracking() on topup.WalletId equals wallet.Id
                             where topup.Id == id
                             select (Guid?)wallet.UserId).SingleOrDefaultAsync(cancellationToken);
        return await operations.ExecuteAsync(adminId, WalletOperationType.ReviewTopup, key, fingerprint,
            ownerId, async token =>
            {
                var topup = await db.WalletTopupRequests.SingleOrDefaultAsync(row => row.Id == id, token)
                    ?? throw WalletService.TopupNotFound();
                var wallet = await db.Wallets.AsNoTracking().SingleAsync(row => row.Id == topup.WalletId, token);
                if (wallet.UserId != ownerId)
                    throw WalletException.Conflict("wallet_operation_conflict", "Check the operation and retry using the same key.");
                if (wallet.UserId == adminId && !options.CanSelfReview)
                    throw WalletException.Forbidden("wallet_self_review", "An Admin cannot review their own top-up.");
                if (topup.Status != WalletTopupStatus.Pending)
                    throw WalletException.Conflict("wallet_topup_reviewed", "This top-up already has a final decision.");
                EnsureActive(wallet.Status);

                var now = clock.GetUtcNow().UtcDateTime;
                var receipt = WalletOperationService.Complete(adminId, WalletOperationType.ReviewTopup, key, fingerprint,
                    topup.Id, 200, approve ? "topup_approved" : "topup_rejected", now);
                if (approve)
                {
                    await PostCreditAsync(wallet, topup, receipt, limits, now, token);
                    topup.Approve(adminId, now);
                }
                else
                {
                    topup.Reject(adminId, now, reason!);
                }

                db.WalletOperations.Add(receipt);
                return WalletOperationService.ToReceipt(receipt, topup);
            }, cancellationToken);
    }

    private Guid AddWallet(Guid userId, DateTime nowUtc)
    {
        var wallet = new Wallet(userId, nowUtc);
        db.Wallets.Add(wallet);
        return wallet.Id;
    }

    private async Task PostCreditAsync(Wallet wallet, WalletTopupRequest topup, WalletOperation operation,
        WalletLimits limits, DateTime now, CancellationToken token)
    {
        WalletMoneyPolicy.CheckTopupLimits(topup.Amount, limits, reviewing: true);
        var cutoff = now.AddHours(-24);
        var recent = await db.WalletTransactions.AsNoTracking().Where(row => row.WalletId == wallet.Id &&
            row.Type == WalletTransactionType.TopupCredit && row.PostedAtUtc > cutoff)
            .SumAsync(row => row.Amount, token);
        if (recent > limits.MaximumCredit24Hours - topup.Amount)
            throw WalletException.Conflict("wallet_daily_credit_limit", "This credit would exceed the 24-hour limit.");

        var posted = await balanceWriter.CreditAsync(db, wallet.Id, wallet.UserId, topup.Amount, limits.MaximumBalance,
            now, token);
        db.WalletTransactions.Add(new WalletTransaction(wallet.Id, operation.Id, WalletTransactionType.TopupCredit,
            topup.Amount, posted.Before, posted.After, posted.Sequence, topup.Id, null, posted.UpdatedAtUtc));
    }

    private static void EnsureActive(WalletStatus status)
    {
        if (status != WalletStatus.Active)
            throw WalletException.Conflict("wallet_frozen", "Wallet is not active.");
    }
}
