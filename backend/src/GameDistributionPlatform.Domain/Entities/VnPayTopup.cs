using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Domain.Entities;

public sealed class VnPayTopup
{
    public const string TxnRefPrefix = "WTP-";
    public const int MaxMerchantLength = 8;
    public const int MaxClientIpLength = 45;
    public const int MaxProviderTransactionNoLength = 15;

    private VnPayTopup() { }

    public VnPayTopup(
        Guid userId,
        Guid walletId,
        decimal amount,
        string merchant,
        string clientIp,
        DateTime createdAtUtc,
        DateTime expiresAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(walletId, Guid.Empty);
        if (amount <= 0 || amount > Wallet.MaximumAmount || amount != decimal.Truncate(amount))
            throw new ArgumentOutOfRangeException(nameof(amount));
        if (string.IsNullOrWhiteSpace(merchant))
            throw new ArgumentException("Merchant code is required.", nameof(merchant));
        if (string.IsNullOrWhiteSpace(clientIp))
            throw new ArgumentException("Client IP is required.", nameof(clientIp));
        if (expiresAtUtc <= createdAtUtc)
            throw new ArgumentOutOfRangeException(nameof(expiresAtUtc));

        Id = Guid.NewGuid();
        UserId = userId;
        WalletId = walletId;
        Amount = amount;
        Currency = Wallet.Vnd;
        Merchant = NormalizeMerchant(merchant);
        ClientIp = TrimToMax(clientIp.Trim(), MaxClientIpLength);
        Status = VnPayTopupStatus.Pending;
        CreatedAtUtc = createdAtUtc;
        ExpiresAtUtc = expiresAtUtc;
    }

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

    public string TxnRef => BuildTxnRef(Id);

    public static string BuildTxnRef(Guid id) => $"{TxnRefPrefix}{id:N}";

    public static bool TryParseTxnRef(string? txnRef, out Guid id)
    {
        id = Guid.Empty;
        if (string.IsNullOrWhiteSpace(txnRef)) return false;
        var trimmed = txnRef.Trim();
        if (!trimmed.StartsWith(TxnRefPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        var raw = trimmed[TxnRefPrefix.Length..];
        return Guid.TryParseExact(raw, "N", out id) && id != Guid.Empty;
    }

    public static string NormalizeMerchant(string merchant) =>
        TrimToMax((merchant ?? string.Empty).Trim(), MaxMerchantLength);

    public void MarkCredited(string providerTransactionNo, Guid creditOperationId, DateTime completedAtUtc)
    {
        if (Status != VnPayTopupStatus.Pending)
            throw new InvalidOperationException("Only a pending VNPay top-up can be credited.");
        if (string.IsNullOrWhiteSpace(providerTransactionNo))
            throw new ArgumentException("Provider transaction number is required.", nameof(providerTransactionNo));
        ArgumentOutOfRangeException.ThrowIfEqual(creditOperationId, Guid.Empty);

        Status = VnPayTopupStatus.Credited;
        ProviderTransactionNo = TrimToMax(providerTransactionNo.Trim(), MaxProviderTransactionNoLength);
        CreditOperationId = creditOperationId;
        CompletedAtUtc = completedAtUtc;
    }

    public void MarkFailed(DateTime completedAtUtc)
    {
        if (Status != VnPayTopupStatus.Pending)
            throw new InvalidOperationException("Only a pending VNPay top-up can be marked failed.");

        Status = VnPayTopupStatus.Failed;
        ProviderTransactionNo = null;
        CreditOperationId = null;
        CompletedAtUtc = completedAtUtc;
    }

    private static string TrimToMax(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
