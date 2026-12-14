namespace GameDistributionPlatform.Application.Exceptions;

public sealed class WalletException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;

    public static WalletException Invalid(string code, string message) => new(400, code, message);
    public static WalletException Forbidden(string code, string message) => new(403, code, message);
    public static WalletException NotFound(string code, string message) => new(404, code, message);
    public static WalletException Conflict(string code, string message) => new(409, code, message);
    public static WalletException Unavailable() =>
        new(503, "wallet_not_ready", "Wallet is temporarily unavailable.");
    public static WalletException UnknownOutcome() =>
        new(503, "operation_outcome_unknown", "Check the outcome using the same idempotency key.");
}
