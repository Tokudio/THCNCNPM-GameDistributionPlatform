using System.Globalization;
using GameDistributionPlatform.Application.Exceptions;
using WalletEntity = GameDistributionPlatform.Domain.Entities.Wallet;

namespace GameDistributionPlatform.Application.Wallet;

public static class WalletMoneyPolicy
{
    public static decimal ParseTopup(string? value, string? currency)
    {
        if (currency != WalletEntity.Vnd)
            throw WalletException.Invalid("wallet_currency_unsupported", "Wallet supports VND only.");

        if (string.IsNullOrEmpty(value) || value.Length > 16 || value.Any(c => !char.IsAsciiDigit(c)) ||
            !decimal.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ||
            amount <= 0 || amount > WalletEntity.MaximumAmount)
            throw WalletException.Invalid("wallet_invalid_amount", "Enter a positive whole VND amount.");

        return amount;
    }

    public static void CheckTopupLimits(decimal amount, WalletLimits limits, bool reviewing = false)
    {
        if (amount >= limits.MinimumTopup && amount <= limits.MaximumTopup) return;

        const string detail = "The top-up amount is outside the configured limits.";
        throw reviewing
            ? WalletException.Conflict("wallet_topup_limits", detail)
            : WalletException.Invalid("wallet_topup_limits", detail);
    }

    public static string Format(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
