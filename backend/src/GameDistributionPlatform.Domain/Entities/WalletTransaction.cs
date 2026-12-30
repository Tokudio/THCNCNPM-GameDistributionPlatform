using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Domain.Entities;

public sealed class WalletTransaction
{
    private WalletTransaction() { }

    public WalletTransaction(Guid walletId, Guid operationId, WalletTransactionType type, decimal amount,
        decimal before, decimal after, long sequence, Guid? topupRequestId, Guid? paymentId, DateTime postedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(walletId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(operationId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);
        if (amount <= 0 || !FitsMoney(amount) || !FitsMoney(before) || !FitsMoney(after))
            throw new ArgumentOutOfRangeException(nameof(amount));

        var valid = type switch
        {
            WalletTransactionType.TopupCredit => topupRequestId is not null && topupRequestId != Guid.Empty &&
                paymentId is null && after == before + amount,
            WalletTransactionType.PurchaseDebit => paymentId is not null && paymentId != Guid.Empty &&
                topupRequestId is null && after == before - amount,
            _ => false
        };
        if (!valid) throw new ArgumentException("Ledger amounts or source do not match the transaction type.");

        Id = Guid.NewGuid();
        WalletId = walletId;
        WalletOperationId = operationId;
        Type = type;
        Amount = amount;
        BalanceBefore = before;
        BalanceAfter = after;
        Sequence = sequence;
        TopupRequestId = topupRequestId;
        PaymentId = paymentId;
        PostedAtUtc = postedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid WalletId { get; private set; }
    public Guid WalletOperationId { get; private set; }
    public WalletTransactionType Type { get; private set; }
    public decimal Amount { get; private set; }
    public decimal BalanceBefore { get; private set; }
    public decimal BalanceAfter { get; private set; }
    public long Sequence { get; private set; }
    public Guid? TopupRequestId { get; private set; }
    public Guid? PaymentId { get; private set; }
    public Guid? VnPayTopupId { get; private set; }
    public Guid? RefundRequestId { get; private set; }
    public DateTime PostedAtUtc { get; private set; }

    public static WalletTransaction CreateRefundCredit(
        Guid walletId,
        Guid operationId,
        decimal amount,
        decimal before,
        decimal after,
        long sequence,
        Guid refundRequestId,
        DateTime postedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(walletId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(operationId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(refundRequestId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);
        if (amount <= 0 || !FitsMoney(amount) || !FitsMoney(before) || !FitsMoney(after) || after != before + amount)
            throw new ArgumentException("Refund ledger amounts do not match.");

        return new WalletTransaction
        {
            Id = Guid.NewGuid(),
            WalletId = walletId,
            WalletOperationId = operationId,
            Type = WalletTransactionType.RefundCredit,
            Amount = amount,
            BalanceBefore = before,
            BalanceAfter = after,
            Sequence = sequence,
            RefundRequestId = refundRequestId,
            PostedAtUtc = postedAtUtc,
        };
    }

    public static WalletTransaction CreateVnPayCredit(
        Guid walletId,
        Guid operationId,
        decimal amount,
        decimal before,
        decimal after,
        long sequence,
        Guid vnPayTopupId,
        DateTime postedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(walletId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(operationId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(vnPayTopupId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequence);
        if (amount <= 0 || !FitsMoney(amount) || !FitsMoney(before) || !FitsMoney(after) || after != before + amount)
            throw new ArgumentException("VNPay top-up ledger amounts do not match.");

        return new WalletTransaction
        {
            Id = Guid.NewGuid(),
            WalletId = walletId,
            WalletOperationId = operationId,
            Type = WalletTransactionType.VnPayCredit,
            Amount = amount,
            BalanceBefore = before,
            BalanceAfter = after,
            Sequence = sequence,
            VnPayTopupId = vnPayTopupId,
            PostedAtUtc = postedAtUtc,
        };
    }

    private static bool FitsMoney(decimal value) =>
        value >= 0 && value <= Wallet.MaximumAmount && decimal.Round(value, 2) == value;
}
