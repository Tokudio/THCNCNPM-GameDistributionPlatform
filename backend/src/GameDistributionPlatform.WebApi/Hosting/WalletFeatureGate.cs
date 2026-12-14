using System.Data;
using System.Data.Common;
using System.Security.Claims;
using System.Threading.RateLimiting;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.WebApi.Hosting;

public sealed class WalletFeatureGate(AppDbContext db, IWalletDatabaseGuard guard, WalletMutationLimiter limiter)
    : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var http = context.HttpContext;
        http.Response.Headers.CacheControl = "no-store";
        var token = http.RequestAborted;
        await guard.VerifyAsync(db, token);
        if (HttpMethods.IsPost(http.Request.Method))
            await limiter.CheckAsync(http, token);
        await next();
    }

    internal static WalletOptions ReadOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection("Wallet");
        if (section["Enabled"] is not { } raw) return new WalletOptions();
        if (!bool.TryParse(raw, out var enabled)) throw WalletException.Unavailable();
        if (!enabled) return new WalletOptions();

        try
        {
            return section.Get<WalletOptions>() ?? throw WalletException.Unavailable();
        }
        catch (InvalidOperationException)
        {
            throw WalletException.Unavailable();
        }
    }
}

internal sealed record WalletHostSafety(bool LocalEnvironment, bool PublishedDemo, bool LocalMainDevelopment = false)
{
    internal bool DemoInstantTopup { get; init; }
}

internal sealed class SqlServerWalletDatabaseGuard(WalletOptions options, WalletHostSafety host) : IWalletDatabaseGuard
{
    private static readonly HashSet<string> ProtectedCatalogs = new(StringComparer.OrdinalIgnoreCase)
    {
        "GameDistributionPlatform_Test",
        "GameDistributionPlatform_Demo",
        "GameDistributionPlatform_Demo_RestoreCheck",
        "GameDistributionPlatform_WalletSandbox_RestoreCheck",
        "master", "model", "msdb", "tempdb"
    };

    private const string TargetCheck = """
        SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), DB_NAME(),
               CONVERT(nvarchar(32), DATABASEPROPERTYEX(DB_NAME(), 'Updateability'));
        """;

    private const string SchemaCheck = """
        SELECT CASE WHEN EXISTS (
            SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = @migration
        ) AND NOT EXISTS (
            SELECT 1 FROM (VALUES
                ('dbo.Wallets',                    'SELECT', 9),
                ('dbo.WalletTopupRequests',        'SELECT', 8),
                ('dbo.WalletTransactions',        'SELECT', 11),
                ('dbo.WalletOperations',          'SELECT', 11),
                ('dbo.Wallets',                    'INSERT', 0),
                ('dbo.Wallets',                    'UPDATE', 0),
                ('dbo.WalletTopupRequests',        'INSERT', 0),
                ('dbo.WalletTopupRequests',        'UPDATE', 0),
                ('dbo.WalletTransactions',        'INSERT', 0),
                ('dbo.WalletOperations',          'INSERT', 0),
                ('dbo.AspNetUsers',                'SELECT', 0),
                ('dbo.AspNetRoles',                'SELECT', 0),
                ('dbo.AspNetUserRoles',            'SELECT', 0)
            ) AS required(ObjectName, RequiredPermission, ExpectedColumns)
            WHERE ISNULL(HAS_PERMS_BY_NAME(required.ObjectName, 'OBJECT', required.RequiredPermission), 0) <> 1
               OR (required.ExpectedColumns > 0 AND required.ExpectedColumns <>
                   (SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID(required.ObjectName, 'U')))
        ) AND NOT EXISTS (
            SELECT 1 FROM (VALUES
                ('dbo.Wallets', 'IX_Wallets_UserId_Currency', 0),
                ('dbo.WalletOperations', 'IX_WalletOperations_ActorUserId_Operation_IdempotencyKey', 0),
                ('dbo.WalletTransactions', 'IX_WalletTransactions_WalletId_Sequence', 0),
                ('dbo.WalletTransactions', 'IX_WalletTransactions_WalletOperationId', 0),
                ('dbo.WalletTransactions', 'IX_WalletTransactions_TopupRequestId', 1),
                ('dbo.WalletTransactions', 'IX_WalletTransactions_PaymentId', 1)
            ) AS required(ObjectName, IndexName, HasFilter)
            WHERE NOT EXISTS (
                SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(required.ObjectName)
                    AND name = required.IndexName AND is_unique = 1 AND is_disabled = 0
                    AND is_hypothetical = 0 AND has_filter = required.HasFilter
            )
        ) AND NOT EXISTS (
            SELECT 1 FROM (VALUES
                ('dbo.Wallets', 'CK_Wallets_Currency'),
                ('dbo.Wallets', 'CK_Wallets_Balance'),
                ('dbo.Wallets', 'CK_Wallets_LastSequence'),
                ('dbo.Wallets', 'CK_Wallets_Status'),
                ('dbo.WalletTopupRequests', 'CK_WalletTopupRequests_Amount'),
                ('dbo.WalletTopupRequests', 'CK_WalletTopupRequests_Decision'),
                ('dbo.WalletTransactions', 'CK_WalletTransactions_Sequence'),
                ('dbo.WalletTransactions', 'CK_WalletTransactions_Money'),
                ('dbo.WalletTransactions', 'CK_WalletTransactions_SourceAndBalance'),
                ('dbo.WalletOperations', 'CK_WalletOperations_Type'),
                ('dbo.WalletOperations', 'CK_WalletOperations_Receipt')
            ) AS required(ObjectName, ConstraintName)
            WHERE NOT EXISTS (
                SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(required.ObjectName)
                    AND name = required.ConstraintName AND is_disabled = 0 AND is_not_trusted = 0
            )
        ) AND EXISTS (
            SELECT 1 FROM sys.foreign_keys fk
            WHERE fk.parent_object_id = OBJECT_ID('dbo.WalletTransactions')
                AND fk.referenced_object_id = OBJECT_ID('dbo.WalletTopupRequests')
                AND fk.name = 'FK_WalletTransactions_WalletTopupRequests_WalletId_TopupRequestId'
                AND fk.is_disabled = 0 AND fk.is_not_trusted = 0
                AND fk.delete_referential_action = 0
        ) THEN 1 ELSE 0 END;
        """;

    private SqlConnection? verifiedConnection;
    private Guid verifiedConnectionId;

    public async Task VerifyCheckoutAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        await VerifyAsync(db, cancellationToken);
        if (!host.LocalMainDevelopment)
            await RequireCheckoutSchemaAsync((SqlConnection)db.Database.GetDbConnection(), cancellationToken);
    }

    private static async Task RequireCheckoutSchemaAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandTimeout = 5;
            command.CommandText = """
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.__EFMigrationsHistory
                    WHERE MigrationId = '20261211004923_EnforceSingleSucceededPaymentPerOrder'
                ) AND EXISTS (
                    SELECT 1 FROM sys.indexes i
                    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                    WHERE i.object_id = OBJECT_ID('dbo.Payments', 'U') AND i.name = 'IX_Payments_OrderId_Succeeded'
                        AND i.is_unique = 1 AND i.is_disabled = 0 AND i.is_hypothetical = 0 AND i.has_filter = 1
                        AND REPLACE(REPLACE(REPLACE(i.filter_definition,'(',''),')',''),' ','') = '[Status]=1'
                        AND ic.key_ordinal = 1 AND COL_NAME(ic.object_id, ic.column_id) = 'OrderId'
                        AND NOT EXISTS (SELECT 1 FROM sys.index_columns other
                            WHERE other.object_id = i.object_id AND other.index_id = i.index_id AND other.key_ordinal > 1)
                ) AND NOT EXISTS (
                    SELECT 1 FROM (VALUES ('dbo.Orders','SELECT'),('dbo.Orders','UPDATE'),
                        ('dbo.OrderItems','SELECT'),('dbo.Games','SELECT'),('dbo.Payments','SELECT'),('dbo.Payments','INSERT'),
                        ('dbo.UserLibraries','SELECT'),('dbo.UserLibraries','INSERT')
                    ) required(object_name,permission)
                    WHERE ISNULL(HAS_PERMS_BY_NAME(required.object_name,'OBJECT',required.permission),0) <> 1
                ) THEN 1 ELSE 0 END;
                """;
            if (await command.ExecuteScalarAsync(cancellationToken) is not 1)
                throw WalletException.Unavailable();
        }
        catch (Exception error) when (error is DbException or TimeoutException or InvalidOperationException)
        {
            throw WalletException.Unavailable();
        }
    }

    public async Task VerifyAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        if (!options.Enabled)
            throw WalletException.NotFound("wallet_unavailable", "Wallet is unavailable.");
        var mainTarget = string.Equals(options.AllowedCatalog, LocalMainWalletHosting.Catalog, StringComparison.OrdinalIgnoreCase);
        if (!host.LocalEnvironment || host.PublishedDemo || !db.Database.IsSqlServer() ||
            string.IsNullOrWhiteSpace(options.AllowedServer) || string.IsNullOrWhiteSpace(options.AllowedCatalog) ||
            options.AllowedServer != options.AllowedServer.Trim() || options.AllowedCatalog != options.AllowedCatalog.Trim() ||
            mainTarget != host.LocalMainDevelopment || ProtectedCatalogs.Contains(options.AllowedCatalog) ||
            options.SchemaMigrationId is not { Length: > 0 and <= 150 })
            throw WalletException.Unavailable();

        options.GetApprovedLimits();
        var connection = (SqlConnection)db.Database.GetDbConnection();
        if (!string.Equals(connection.Database, options.AllowedCatalog, StringComparison.OrdinalIgnoreCase))
            throw WalletException.Unavailable();
        if (mainTarget && (!LocalMainWalletHosting.AllowsConnection(connection.ConnectionString) ||
            !string.Equals(options.AllowedServer, LocalMainWalletHosting.Server, StringComparison.OrdinalIgnoreCase) ||
            options.SchemaMigrationId != LocalMainWalletHosting.Migration))
            throw WalletException.Unavailable();

        if (connection == verifiedConnection && connection.State == ConnectionState.Open &&
            connection.ClientConnectionId == verifiedConnectionId)
            return;

        try
        {
            // The request DbContext retains this connection for queries and command transactions.
            await db.Database.OpenConnectionAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandTimeout = 5;
            command.CommandText = TargetCheck;
            await using (var target = await command.ExecuteReaderAsync(cancellationToken))
            {
                if (!await target.ReadAsync(cancellationToken) || target.IsDBNull(0) || target.IsDBNull(2) ||
                    !string.Equals(target.GetString(0), options.AllowedServer, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(target.GetString(1), options.AllowedCatalog, StringComparison.OrdinalIgnoreCase) ||
                    ProtectedCatalogs.Contains(target.GetString(1)) || target.GetString(2) != "READ_WRITE")
                    throw WalletException.Unavailable();
            }

            if (mainTarget)
                await LocalMainWalletHosting.VerifyTargetAsync(connection, cancellationToken);

            command.CommandText = SchemaCheck;
            command.Parameters.Add(new SqlParameter("@migration", SqlDbType.NVarChar, 150) { Value = options.SchemaMigrationId });
            if (await command.ExecuteScalarAsync(cancellationToken) is not 1)
                throw WalletException.Unavailable();
            if (mainTarget)
                await RequireCheckoutSchemaAsync(connection, cancellationToken);

            verifiedConnection = connection;
            verifiedConnectionId = connection.ClientConnectionId;
        }
        catch (Exception error) when (error is DbException or TimeoutException or InvalidOperationException)
        {
            throw WalletException.Unavailable();
        }
    }
}

public sealed class WalletMutationLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<(Guid Actor, bool Review)> limiter = PartitionedRateLimiter.Create(
        (ValueTuple<Guid, bool> command) =>
        {
            const int bucketCount = 16_384;
            var bucket = (int)(unchecked((uint)command.Item1.GetHashCode()) % bucketCount);
            return RateLimitPartition.GetFixedWindowLimiter((bucket, command.Item2), key =>
                new FixedWindowRateLimiterOptions
                {
                    PermitLimit = key.Item2 ? 30 : 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });
        });

    internal async Task CheckAsync(HttpContext context, CancellationToken token)
    {
        if (!Guid.TryParse(context.User.FindFirstValue("sub"), out var actor) || actor == Guid.Empty)
            throw new WalletException(401, "wallet_invalid_identity", "Invalid wallet identity.");

        var review = context.Request.Path.StartsWithSegments("/api/v1/admin/wallet",
            StringComparison.OrdinalIgnoreCase);
        using var lease = await limiter.AcquireAsync((actor, review), cancellationToken: token);
        if (lease.IsAcquired) return;
        context.Response.Headers.RetryAfter = "60";
        throw new WalletException(429, "wallet_rate_limited", "Try the wallet operation again later.");
    }

    public void Dispose() => limiter.Dispose();
}
