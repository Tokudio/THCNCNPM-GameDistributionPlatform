namespace GameDistributionPlatform.Infrastructure.Data.Wallets;

// Verification must leave the verified connection available to the caller.
public interface IWalletDatabaseGuard
{
    Task VerifyAsync(AppDbContext db, CancellationToken cancellationToken);
    Task VerifyCheckoutAsync(AppDbContext db, CancellationToken cancellationToken);
}
