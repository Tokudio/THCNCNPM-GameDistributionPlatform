using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.WebApi.Hosting;

internal static class LocalMainWalletHosting
{
    internal const string Server = LocalMainHosting.Server;
    internal const string Catalog = LocalMainHosting.Catalog;
    internal const string Migration = "20261211004923_EnforceSingleSucceededPaymentPerOrder";

    internal static bool Configure(WebApplicationBuilder builder, bool publishedDemo, bool forwarding)
    {
        if (!builder.Configuration.GetValue<bool>("Wallet:LocalMainDevelopment")) return false;

        LocalMainHosting.ConfigureLoopback(builder, publishedDemo, forwarding);
        return true;
    }

    internal static bool AllowsConnection(string? value) => LocalMainHosting.AllowsConnection(value);

    internal static bool IsLoopbackRequest(HttpContext http) => LocalMainHosting.IsLoopbackRequest(http);

    internal static async Task VerifyDatabaseAsync(IServiceProvider services, IConfiguration configuration,
        CancellationToken token)
    {
        await using var scope = services.CreateAsyncScope();
        if (WalletFeatureGate.ReadOptions(configuration).Enabled)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var guard = scope.ServiceProvider.GetRequiredService<IWalletDatabaseGuard>();
            await guard.VerifyCheckoutAsync(db, token);
            return;
        }

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!AllowsConnection(connectionString)) throw WalletException.Unavailable();
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        await VerifyTargetAsync(connection, token);
    }

    internal static async Task VerifyTargetAsync(SqlConnection connection, CancellationToken token)
    {
        if (!await LocalMainHosting.MatchesDatabaseAsync(connection, token))
            throw WalletException.Unavailable();
    }
}
