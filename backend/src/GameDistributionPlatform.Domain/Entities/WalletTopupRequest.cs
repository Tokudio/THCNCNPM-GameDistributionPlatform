using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Domain.Entities;

public sealed class WalletTopupRequest
{
    public const int MaximumReasonLength = 500;

    private WalletTopupRequest() { }

    public WalletTopupRequest(Guid walletId, decimal amount, DateTime requestedAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(walletId, Guid.Empty);
        if (amount <= 0 || amount > Wallet.MaximumAmount || amount != decimal.Truncate(amount))
            throw new ArgumentOutOfRangeException(nameof(amount));

        Id = Guid.NewGuid();
        WalletId = walletId;
        Amount = amount;
        RequestedAtUtc = requestedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid WalletId { get; private set; }
    public decimal Amount { get; private set; }
    public WalletTopupStatus Status { get; private set; }
    public DateTime RequestedAtUtc { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public string? RejectionReason { get; private set; }

    public void Approve(Guid reviewer, DateTime nowUtc) =>
        Review(reviewer, nowUtc, WalletTopupStatus.Approved, null);

    public void Reject(Guid reviewer, DateTime nowUtc, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > MaximumReasonLength)
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Review(reviewer, nowUtc, WalletTopupStatus.Rejected, reason);
    }

    private void Review(Guid reviewer, DateTime nowUtc, WalletTopupStatus status, string? reason)
    {
        if (Status != WalletTopupStatus.Pending)
            throw new InvalidOperationException("Only a pending top-up can be reviewed.");

        ArgumentOutOfRangeException.ThrowIfEqual(reviewer, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfLessThan(nowUtc, RequestedAtUtc);
        Status = status;
        ReviewedAtUtc = nowUtc;
        ReviewedByUserId = reviewer;
        RejectionReason = reason;
    }
}
