using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Payments;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class WalletVnPayTopupService(
    AppDbContext db,
    IWalletBalanceWriter balanceWriter,
    WalletOptions walletOptions,
    IOptions<VnPayOptions> vnPayOptionsAccessor,
    TimeProvider clock,
    IWalletDatabaseGuard guard,
    ILogger<WalletVnPayTopupService> logger) : IWalletVnPayTopupService
{
    public async Task<CreateWalletVnPayTopupResponse> CreateAsync(
        Guid userId,
        CreateWalletTopupRequest request,
        string? clientIp,
        CancellationToken cancellationToken)
    {
        var vnPay = vnPayOptionsAccessor.Value;
        if (!vnPay.IsConfigured)
        {
            throw WalletException.NotFound("wallet_vnpay_unavailable", "Nạp ví qua VNPay hiện chưa được cấu hình.");
        }

        var amount = WalletMoneyPolicy.ParseTopup(request.Amount, request.Currency);
        var limits = walletOptions.GetApprovedLimits();
        WalletMoneyPolicy.CheckTopupLimits(amount, limits);

        await guard.VerifyAsync(db, cancellationToken);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (!await CheckoutAccountLock.IsActiveAsync(db, userId, cancellationToken))
            {
                throw new WalletException(401, "wallet_account_inactive", "User account is inactive or unavailable.");
            }

            var nowOffset = clock.GetUtcNow();
            var nowUtc = nowOffset.UtcDateTime;

            var existingWallet = await db.Wallets.AsNoTracking()
                .SingleOrDefaultAsync(row => row.UserId == userId && row.Currency == Wallet.Vnd, cancellationToken);

            Guid walletId;
            decimal currentBalance;
            if (existingWallet is not null)
            {
                if (existingWallet.Status != WalletStatus.Active)
                    throw WalletException.Conflict("wallet_frozen", "Wallet is not active.");
                walletId = existingWallet.Id;
                currentBalance = existingWallet.Balance;
            }
            else
            {
                var createdWallet = new Wallet(userId, nowUtc);
                db.Wallets.Add(createdWallet);
                await db.SaveChangesAsync(cancellationToken);
                walletId = createdWallet.Id;
                currentBalance = 0m;
                db.Entry(createdWallet).State = EntityState.Detached;
            }

            if (currentBalance > limits.MaximumBalance - amount)
            {
                throw WalletException.Conflict("wallet_balance_limit", "This top-up would exceed the wallet balance limit.");
            }

            await CheckDailyCreditLimitAsync(walletId, amount, limits, nowUtc, cancellationToken);

            var expireMinutes = vnPay.ExpireMinutes > 0 ? vnPay.ExpireMinutes : 15;
            var expiresAtUtc = nowOffset.AddMinutes(expireMinutes).UtcDateTime;
            var normalizedIp = VnPayProtocol.NormalizeClientIp(clientIp);
            var topup = new VnPayTopup(userId, walletId, amount, vnPay.TmnCode, normalizedIp, nowUtc, expiresAtUtc);

            var built = VnPayProtocol.BuildPaymentUrl(
                vnPay,
                topup.TxnRef,
                amount,
                $"Nap vi GameVault {topup.TxnRef}",
                normalizedIp,
                nowOffset,
                returnUrlOverride: vnPay.ResolveWalletReturnUrl());

            db.VnPayTopups.Add(topup);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new CreateWalletVnPayTopupResponse(
                topup.Id,
                topup.TxnRef,
                WalletMoneyPolicy.Format(amount),
                Wallet.Vnd,
                built.PaymentUrl,
                built.ExpiresAtUtc);
        }
        catch (Exception error) when (error.GetBaseException() is SqlException { Number: 1205 or 1222 or 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            throw WalletException.Conflict("wallet_operation_conflict", "Check the operation and retry.");
        }
    }

    public async Task<WalletVnPayConfirmResponse> ConfirmReturnAsync(
        Guid userId,
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken)
    {
        var vnPay = vnPayOptionsAccessor.Value;
        if (!vnPay.IsConfigured)
        {
            throw new BadRequestException("VNPay chưa được cấu hình (thiếu VnPay:TmnCode hoặc VnPay:HashSecret).");
        }

        if (queryParameters is null || queryParameters.Count == 0)
        {
            throw new BadRequestException("Thiếu tham số phản hồi từ VNPay.");
        }

        if (!VnPayProtocol.VerifySignature(queryParameters, vnPay.HashSecret))
        {
            throw new BadRequestException("Chữ ký phản hồi VNPay không hợp lệ.");
        }

        var tmnCode = ReadParam(queryParameters, "vnp_TmnCode");
        if (!string.Equals(tmnCode, vnPay.TmnCode.Trim(), StringComparison.Ordinal))
        {
            throw new BadRequestException("Mã website VNPay (vnp_TmnCode) không khớp.");
        }

        var txnRef = ReadParam(queryParameters, "vnp_TxnRef");
        if (!VnPayTopup.TryParseTxnRef(txnRef, out var topupId))
        {
            throw new BadRequestException("Mã tham chiếu nạp ví VNPay (vnp_TxnRef) không hợp lệ.");
        }

        var amountRaw = ReadParam(queryParameters, "vnp_Amount");
        if (string.IsNullOrWhiteSpace(amountRaw) ||
            !long.TryParse(amountRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var receivedAmount))
        {
            throw new BadRequestException("Số tiền phản hồi VNPay (vnp_Amount) không hợp lệ.");
        }

        var responseCode = ReadParam(queryParameters, "vnp_ResponseCode") ?? string.Empty;
        var transactionStatus = ReadParam(queryParameters, "vnp_TransactionStatus");
        var transactionNo = ReadParam(queryParameters, "vnp_TransactionNo");

        var limits = walletOptions.GetApprovedLimits();
        await guard.VerifyAsync(db, cancellationToken);

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            if (!await CheckoutAccountLock.IsActiveAsync(db, userId, cancellationToken))
            {
                throw new UnauthorizedException("User account not found or is inactive.");
            }

            var topup = await db.VnPayTopups.SingleOrDefaultAsync(row => row.Id == topupId, cancellationToken);
            if (topup is null || topup.UserId != userId)
            {
                throw new NotFoundException("Không tìm thấy giao dịch nạp ví VNPay tương ứng.");
            }

            if (!string.Equals(topup.Merchant, VnPayTopup.NormalizeMerchant(vnPay.TmnCode), StringComparison.Ordinal))
            {
                throw new BadRequestException("Mã website VNPay không khớp với phiên nạp ví.");
            }

            if (receivedAmount != VnPayProtocol.ToVnPayAmount(topup.Amount))
            {
                throw new BadRequestException("Số tiền từ VNPay không khớp với yêu cầu nạp ví.");
            }

            var (response, _) = await SettleAsync(topup, limits, responseCode, transactionStatus, transactionNo, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch (Exception error) when (error.GetBaseException() is SqlException { Number: 1205 or 1222 or 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            throw new ConflictException("Giao dịch nạp ví đang được xử lý đồng thời. Vui lòng kiểm tra lại số dư ví.");
        }
    }

    public async Task<VnPayIpnResponse> ProcessIpnAsync(
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken)
    {
        var vnPay = vnPayOptionsAccessor.Value;
        if (!vnPay.IsConfigured)
        {
            return new VnPayIpnResponse("99", "VNPay configuration missing");
        }

        if (queryParameters is null ||
            queryParameters.Count == 0 ||
            !VnPayProtocol.VerifySignature(queryParameters, vnPay.HashSecret))
        {
            return new VnPayIpnResponse("97", "Invalid signature");
        }

        var tmnCode = ReadParam(queryParameters, "vnp_TmnCode");
        if (!string.Equals(tmnCode, vnPay.TmnCode.Trim(), StringComparison.Ordinal))
        {
            return new VnPayIpnResponse("97", "Invalid signature");
        }

        var txnRef = ReadParam(queryParameters, "vnp_TxnRef");
        if (!VnPayTopup.TryParseTxnRef(txnRef, out var topupId))
        {
            return new VnPayIpnResponse("01", "Order not found");
        }

        var amountRaw = ReadParam(queryParameters, "vnp_Amount");
        if (string.IsNullOrWhiteSpace(amountRaw) ||
            !long.TryParse(amountRaw, NumberStyles.None, CultureInfo.InvariantCulture, out var receivedAmount))
        {
            return new VnPayIpnResponse("04", "Invalid amount");
        }

        var responseCode = ReadParam(queryParameters, "vnp_ResponseCode") ?? string.Empty;
        var transactionStatus = ReadParam(queryParameters, "vnp_TransactionStatus");
        var transactionNo = ReadParam(queryParameters, "vnp_TransactionNo");

        try
        {
            var limits = walletOptions.GetApprovedLimits();
            await guard.VerifyAsync(db, cancellationToken);

            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var topup = await db.VnPayTopups.SingleOrDefaultAsync(row => row.Id == topupId, cancellationToken);
            if (topup is null ||
                !string.Equals(topup.Merchant, VnPayTopup.NormalizeMerchant(vnPay.TmnCode), StringComparison.Ordinal))
            {
                return new VnPayIpnResponse("01", "Order not found");
            }

            if (receivedAmount != VnPayProtocol.ToVnPayAmount(topup.Amount))
            {
                return new VnPayIpnResponse("04", "Invalid amount");
            }

            var (_, alreadyProcessed) = await SettleAsync(topup, limits, responseCode, transactionStatus, transactionNo, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return alreadyProcessed
                ? new VnPayIpnResponse("02", "Order already confirmed")
                : new VnPayIpnResponse("00", "Confirm Success");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError("VNPay wallet top-up IPN failed ({ErrorType}).", ex.GetType().Name);
            return new VnPayIpnResponse("99", "Unknown error");
        }
    }

    private async Task<(WalletVnPayConfirmResponse Response, bool AlreadyProcessed)> SettleAsync(
        VnPayTopup topup,
        WalletLimits limits,
        string responseCode,
        string? transactionStatus,
        string? transactionNo,
        CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var isSuccess = string.Equals(responseCode, "00", StringComparison.Ordinal) &&
                        (string.IsNullOrEmpty(transactionStatus) || string.Equals(transactionStatus, "00", StringComparison.Ordinal));

        if (topup.Status == VnPayTopupStatus.Credited)
        {
            var currentBalance = await db.Wallets.AsNoTracking()
                .Where(row => row.Id == topup.WalletId)
                .Select(row => (decimal?)row.Balance)
                .SingleOrDefaultAsync(cancellationToken);

            return (new WalletVnPayConfirmResponse(
                topup.Id,
                topup.TxnRef,
                VnPayTopupStatus.Credited,
                WalletMoneyPolicy.Format(topup.Amount),
                topup.Currency,
                currentBalance.HasValue ? WalletMoneyPolicy.Format(currentBalance.Value) : null,
                AlreadyProcessed: true,
                ResponseCode: "00",
                TransactionNo: topup.ProviderTransactionNo,
                Message: "Giao dịch nạp ví VNPay này đã được cộng tiền trước đó."), true);
        }

        if (topup.Status == VnPayTopupStatus.Failed)
        {
            return (new WalletVnPayConfirmResponse(
                topup.Id,
                topup.TxnRef,
                VnPayTopupStatus.Failed,
                WalletMoneyPolicy.Format(topup.Amount),
                topup.Currency,
                BalanceAfter: null,
                AlreadyProcessed: true,
                ResponseCode: responseCode,
                TransactionNo: TrimOrNull(transactionNo, VnPayTopup.MaxProviderTransactionNoLength),
                Message: VnPayProtocol.MapResponseMessage(responseCode)), true);
        }

        if (!isSuccess)
        {
            var failureMessage = VnPayProtocol.MapResponseMessage(responseCode);
            topup.MarkFailed(nowUtc);
            await db.SaveChangesAsync(cancellationToken);

            return (new WalletVnPayConfirmResponse(
                topup.Id,
                topup.TxnRef,
                VnPayTopupStatus.Failed,
                WalletMoneyPolicy.Format(topup.Amount),
                topup.Currency,
                BalanceAfter: null,
                AlreadyProcessed: false,
                ResponseCode: responseCode,
                TransactionNo: TrimOrNull(transactionNo, VnPayTopup.MaxProviderTransactionNoLength),
                Message: failureMessage), false);
        }

        var wallet = await db.Wallets.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == topup.WalletId && row.UserId == topup.UserId, cancellationToken)
            ?? throw WalletException.Conflict("wallet_not_found", "Wallet was not found.");

        if (wallet.Status != WalletStatus.Active)
        {
            throw WalletException.Conflict("wallet_frozen", "Wallet is not active.");
        }

        var providerTxNo = TrimOrNull(transactionNo, VnPayTopup.MaxProviderTransactionNoLength)
            ?? topup.Id.ToString("N")[..VnPayTopup.MaxProviderTransactionNoLength];

        var duplicateProviderTx = await db.VnPayTopups.AsNoTracking().AnyAsync(
            row => row.Merchant == topup.Merchant && row.ProviderTransactionNo == providerTxNo && row.Id != topup.Id,
            cancellationToken);
        if (duplicateProviderTx)
        {
            throw WalletException.Conflict("wallet_operation_conflict", "VNPay transaction number was already used.");
        }

        await CheckDailyCreditLimitAsync(wallet.Id, topup.Amount, limits, nowUtc, cancellationToken);

        var posted = await balanceWriter.CreditAsync(
            db, wallet.Id, topup.UserId, topup.Amount, limits.MaximumBalance, nowUtc, cancellationToken);

        var requestHash = SHA256.HashData(Encoding.UTF8.GetBytes($"vnpay-topup-confirm:{topup.Id:N}"));
        var operation = new WalletOperation(
            topup.UserId,
            WalletOperationType.ConfirmVnPay,
            topup.Id,
            requestHash,
            fingerprintVersion: 1,
            resourceId: topup.Id,
            outcomeCode: "vnpay_topup_credited",
            httpStatus: 200,
            receiptVersion: 1,
            completedAtUtc: nowUtc);

        var ledger = WalletTransaction.CreateVnPayCredit(
            wallet.Id,
            operation.Id,
            topup.Amount,
            posted.Before,
            posted.After,
            posted.Sequence,
            topup.Id,
            posted.UpdatedAtUtc);

        topup.MarkCredited(providerTxNo, operation.Id, nowUtc);
        db.WalletOperations.Add(operation);
        db.WalletTransactions.Add(ledger);

        var userNote = Notification.CreateWalletVnPayTopupCredited(topup.UserId, topup.Id, topup.Amount, providerTxNo, nowUtc);
        if (!await db.Notifications.AsNoTracking().AnyAsync(
            row => row.UserId == topup.UserId && row.EventKey == userNote.EventKey,
            cancellationToken))
        {
            db.Notifications.Add(userNote);
        }

        await db.SaveChangesAsync(cancellationToken);

        return (new WalletVnPayConfirmResponse(
            topup.Id,
            topup.TxnRef,
            VnPayTopupStatus.Credited,
            WalletMoneyPolicy.Format(topup.Amount),
            topup.Currency,
            WalletMoneyPolicy.Format(posted.After),
            AlreadyProcessed: false,
            ResponseCode: "00",
            TransactionNo: providerTxNo,
            Message: "Nạp tiền vào ví qua VNPay thành công."), false);
    }

    private async Task CheckDailyCreditLimitAsync(
        Guid walletId,
        decimal amount,
        WalletLimits limits,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var cutoff = nowUtc.AddHours(-24);
        var recent = await db.WalletTransactions.AsNoTracking()
            .Where(row => row.WalletId == walletId &&
                (row.Type == WalletTransactionType.TopupCredit || row.Type == WalletTransactionType.VnPayCredit) &&
                row.PostedAtUtc > cutoff)
            .SumAsync(row => row.Amount, cancellationToken);
        if (recent > limits.MaximumCredit24Hours - amount)
        {
            throw WalletException.Conflict("wallet_daily_credit_limit", "This credit would exceed the 24-hour limit.");
        }
    }

    private static string? ReadParam(IReadOnlyDictionary<string, string> queryParameters, string key)
    {
        if (queryParameters.TryGetValue(key, out var exact))
        {
            return exact;
        }

        foreach (var pair in queryParameters)
        {
            if (pair.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return null;
    }

    private static string? TrimOrNull(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

