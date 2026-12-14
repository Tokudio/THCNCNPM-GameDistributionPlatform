using System.Data;
using System.Net;
using Microsoft.Data.SqlClient;

namespace GameDistributionPlatform.WebApi.Hosting;

internal static class LocalMainHosting
{
    internal const string Server = "LAPTOP-UI1V2NBG";
    internal const string Catalog = "GameDistributionPlatformDb";
    private const int HttpPort = 5105;
    private const int HttpsPort = 7255;
    private const int DatabaseId = 30;
    private static readonly Guid DatabaseGuid = Guid.Parse("CA3CDD46-1A97-4B70-ACBE-2B8FEDA584B3");

    internal static bool Configure(WebApplicationBuilder builder, bool publishedDemo, bool forwarding)
    {
        if (!builder.Configuration.GetValue<bool>("LocalMain:Enabled")) return false;

        if (builder.Configuration.GetValue<bool>("Wallet:LocalMainDevelopment") ||
            builder.Configuration.GetValue<bool>("Wallet:Enabled") ||
            builder.Configuration.GetValue<bool>("Wallet:DemoInstantTopup"))
            throw new InvalidOperationException("The Main application profile requires Wallet and Demo Instant Top-up to be disabled.");

        ConfigureLoopback(builder, publishedDemo, forwarding);
        return true;
    }

    internal static void ConfigureLoopback(WebApplicationBuilder builder, bool publishedDemo, bool forwarding)
    {
        if (!builder.Environment.IsDevelopment() || !OperatingSystem.IsWindows() || publishedDemo || forwarding ||
            builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any() ||
            !AllowsConnection(builder.Configuration.GetConnectionString("DefaultConnection")))
            throw new InvalidOperationException("Local Main requires Development, dedicated loopback listeners and the pinned local SQL Server connection.");

        builder.WebHost.UseKestrel(options =>
        {
            options.Configure(new ConfigurationBuilder().Build(), reloadOnChange: false);
            options.ListenLocalhost(HttpPort);
            options.ListenLocalhost(HttpsPort, endpoint => endpoint.UseHttps());
        });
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

    internal static async Task VerifyDatabaseAsync(IConfiguration configuration, CancellationToken token)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!AllowsConnection(connectionString))
            throw new InvalidOperationException("The Main application requires the pinned local SQL Server connection.");

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        if (!await MatchesDatabaseAsync(connection, token))
            throw new InvalidOperationException("SQL Server did not verify the identity and state of the Main database.");
    }

    internal static async Task<bool> MatchesDatabaseAsync(SqlConnection connection, CancellationToken token)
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
        return await command.ExecuteScalarAsync(token) is Guid id && id == DatabaseGuid;
    }
}
