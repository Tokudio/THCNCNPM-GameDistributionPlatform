using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Domain.Entities;

public sealed class Wallet
{
    public const string Vnd = "VND";
    public const decimal MaximumAmount = 9_999_999_999_999_999.99m;

    private Wallet() { }

    public Wallet(Guid userId, DateTime nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        Id = Guid.NewGuid();
        UserId = userId;
        CreatedAtUtc = UpdatedAtUtc = nowUtc;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Currency { get; private set; } = Vnd;
    public decimal Balance { get; private set; }
    public WalletStatus Status { get; private set; } = WalletStatus.Active;
    public long LastSequence { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
}
