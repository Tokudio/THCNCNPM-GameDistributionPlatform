using System.Data;
using System.Net;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.WebApi.Hosting;

internal static class LocalMainWalletHosting
{
    internal const string Server = "LAPTOP-UI1V2NBG";
    internal const string Catalog = "GameDistributionPlatformDb";
    internal const string Migration = "20261211004923_EnforceSingleSucceededPaymentPerOrder";
    private const int Port = 5106;
    private const int DatabaseId = 30;
    private static readonly Guid DatabaseGuid = Guid.Parse("CA3CDD46-1A97-4B70-ACBE-2B8FEDA584B3");

    internal static bool Configure(WebApplicationBuilder builder, bool publishedDemo, bool forwarding)
    {
        if (!builder.Configuration.GetValue<bool>("Wallet:LocalMainDevelopment")) return false;

        if (!builder.Environment.IsDevelopment() || !OperatingSystem.IsWindows() || publishedDemo || forwarding ||
            builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any() ||
            !AllowsConnection(builder.Configuration.GetConnectionString("DefaultConnection")))
            throw new InvalidOperationException("Local Main Wallet requires Development, a dedicated loopback listener and the pinned local SQL Server connection.");

        builder.WebHost.UseKestrel(options =>
        {
            options.Configure(new ConfigurationBuilder().Build(), reloadOnChange: false);
            options.Listen(IPAddress.Loopback, Port);
        });
        return true;
    }

    internal static bool AllowsConnection(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var connection = new SqlConnectionStringBuilder(value);
        return string.Equals(connection.DataSource, "lpc:" + Server, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(connection.InitialCatalog, Catalog, StringComparison.OrdinalIgnoreCase) &&
            connection.IntegratedSecurity && string.IsNullOrEmpty(connection.AttachDBFilename) &&
            !connection.UserInstance && !connection.MultipleActiveResultSets;
    }

    internal static bool IsLoopbackRequest(HttpContext http)
    {
        var name = http.Request.Host.Host;
        return http.Connection.LocalIpAddress is { } local && IPAddress.IsLoopback(local) &&
            http.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote) &&
            (string.Equals(name, "localhost", StringComparison.OrdinalIgnoreCase) ||
                (IPAddress.TryParse(name, out var host) && IPAddress.IsLoopback(host)));
    }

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
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 5;
        command.CommandText = """
            SELECT r.database_guid FROM sys.database_recovery_status r
            JOIN sys.databases d ON d.database_id = r.database_id
            WHERE d.database_id = @id AND d.database_id = DB_ID() AND d.name = @catalog
                AND CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')) = @server
                AND @@SERVICENAME = 'MSSQLSERVER' AND d.state_desc = 'ONLINE' AND d.is_read_only = 0
                AND CONNECTIONPROPERTY('net_transport') = 'Shared memory'
                AND CONNECTIONPROPERTY('auth_scheme') IN ('NTLM','KERBEROS');
            """;
        command.Parameters.Add("@id", SqlDbType.Int).Value = DatabaseId;
        command.Parameters.Add("@catalog", SqlDbType.NVarChar, 128).Value = Catalog;
        command.Parameters.Add("@server", SqlDbType.NVarChar, 128).Value = Server;
        if (await command.ExecuteScalarAsync(token) is not Guid id || id != DatabaseGuid)
            throw WalletException.Unavailable();
    }
}
