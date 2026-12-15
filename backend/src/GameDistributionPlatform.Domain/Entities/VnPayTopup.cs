using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Domain.Entities;

// Retained for the applied migration and historical ledger references.
public sealed class VnPayTopup
{
    private VnPayTopup() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid WalletId { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = Wallet.Vnd;
    public string Merchant { get; private set; } = null!;
    public string ClientIp { get; private set; } = null!;
    public VnPayTopupStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public string? ProviderTransactionNo { get; private set; }
    public Guid? CreditOperationId { get; private set; }
}
