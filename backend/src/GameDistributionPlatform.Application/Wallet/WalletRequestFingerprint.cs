using System.Security.Cryptography;
using System.Text.Json;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using WalletEntity = GameDistributionPlatform.Domain.Entities.Wallet;

namespace GameDistributionPlatform.Application.Wallet;

public static class WalletRequestFingerprint
{
    public const int Version = 1;

    public static Guid ParseKey(string? value)
    {
        if (value is not { Length: 36 } || !Guid.TryParseExact(value, "D", out var key) ||
            value[14] != '4' || char.ToUpperInvariant(value[19]) is not ('8' or '9' or 'A' or 'B'))
            throw WalletException.Invalid("wallet_invalid_idempotency_key", "Supply one UUID v4 in Idempotency-Key.");

        return key;
    }

    public static byte[] CreateTopup(decimal amount) =>
        Hash("create-topup", WalletEntity.Vnd, WalletMoneyPolicy.Format(amount));

    public static byte[] DemoTopup(decimal amount) =>
        Hash("demo-instant-topup", WalletEntity.Vnd, WalletMoneyPolicy.Format(amount));

    public static byte[] Checkout(Guid orderId) => Hash("wallet-checkout", orderId.ToString("D"));

    public static byte[] ReviewTopup(Guid id, bool approved, string? reason) =>
        Hash("review-topup", id.ToString("D"), approved ? "approve" : "reject", reason);

    public static string? NormalizeReview(string? decision, string? reason)
    {
        if (decision == "approve" && reason is null) return null;
        if (decision == "reject" && !string.IsNullOrWhiteSpace(reason) &&
            reason.Trim().Length <= WalletTopupRequest.MaximumReasonLength && !reason.Any(char.IsControl))
            return reason.Trim();

        throw WalletException.Invalid("wallet_invalid_review", "Select approve or reject, with a reason only for rejection.");
    }

    public static WalletOperationType ParseOperation(string value, bool admin) =>
        (value, admin) switch
        {
            ("create-topup", false) => WalletOperationType.CreateTopup,
            ("review-topup", true) => WalletOperationType.ReviewTopup,
            _ => throw WalletException.NotFound("wallet_operation_not_found", "Wallet operation was not found.")
        };

    // V1 hashes a JSON array of fixed-position fields. Changing the representation requires a new version.
    private static byte[] Hash(params string?[] fields) => SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(fields));
}
