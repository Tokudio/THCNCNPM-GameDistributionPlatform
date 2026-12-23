using GameDistributionPlatform.Application.Exceptions;
using WalletEntity = GameDistributionPlatform.Domain.Entities.Wallet;

namespace GameDistributionPlatform.Application.Wallet;

public sealed class WalletOptions
{
    public bool Enabled { get; init; }
    public bool LimitsApproved { get; init; }
    public decimal? MinimumTopup { get; init; }
    public decimal? MaximumTopup { get; init; }
    public decimal? MaximumCredit24Hours { get; init; }
    public decimal? MaximumBalance { get; init; }
    public string? AllowedServer { get; init; }
    public string? AllowedCatalog { get; init; }
    public string? SchemaMigrationId { get; init; }
    public bool LocalMainDevelopment { get; init; }
    public bool AllowSelfReviewInLocalDevelopment { get; init; }
    public bool CanSelfReview => LocalMainDevelopment && AllowSelfReviewInLocalDevelopment;

    public WalletLimits GetApprovedLimits()
    {
        if (!LimitsApproved || MinimumTopup is not { } minimum || MaximumTopup is not { } maximum ||
            MaximumCredit24Hours is not { } daily || MaximumBalance is not { } balance ||
            !WholeAmount(minimum) || !WholeAmount(maximum) || !WholeAmount(daily) || !WholeAmount(balance) ||
            minimum > maximum || maximum > daily || maximum > balance)
            throw WalletException.Unavailable();

        return new WalletLimits(minimum, maximum, daily, balance);
    }

    private static bool WholeAmount(decimal amount) =>
        amount > 0 && amount <= WalletEntity.MaximumAmount && decimal.Truncate(amount) == amount;
}

public sealed record WalletLimits(decimal MinimumTopup, decimal MaximumTopup,
    decimal MaximumCredit24Hours, decimal MaximumBalance)
{
    public static WalletLimits Recommended { get; } = new(10_000m, 5_000_000m, 10_000_000m, 20_000_000m);
}
