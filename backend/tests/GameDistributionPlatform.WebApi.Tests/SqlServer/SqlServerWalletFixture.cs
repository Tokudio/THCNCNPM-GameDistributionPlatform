using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.Json;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

internal sealed class WalletSqlFactAttribute : FactAttribute
{
    public const string Authorization = "GDP_WALLET_SQL_LIVE";
    public const string RunVariable = "GDP_WALLET_SQL_RUN_ID";
    public static bool Enabled => Environment.GetEnvironmentVariable(Authorization) == "1";

    public WalletSqlFactAttribute()
    {
        if (!Enabled) Skip = $"NOT RUN. Set {Authorization}=1 and supply {RunVariable} for Gate D.";
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WalletSqlCollection : ICollectionFixture<SqlServerWalletFixture>
{
    public const string Name = "Wallet SQL Server Live";
}

public class SqlServerWalletFixture : IAsyncLifetime
{
    private readonly CancellationTokenSource deadline = new(TimeSpan.FromMinutes(6));
    private readonly WalletSqlSessionGuard guard = new();
    private readonly WalletSqlTestHost testHost = new();
    private SqlConnection? lease;
    private TestServer? host;
    private WebApplication? application;
    private bool ready;
    private Guid adminRole;
    private Guid userRole;

    public Guid RunId { get; private set; }
    protected virtual string FixtureTag => "wd";
    protected virtual string GateName => "Gate D";
    protected virtual string AuthorizationVariable => WalletSqlFactAttribute.Authorization;
    protected virtual string RunVariable => WalletSqlFactAttribute.RunVariable;
    protected virtual string[] RetainedFixtureTags => ["wd"];
    internal virtual WalletSqlHostProfile MainProfile => new();
    internal virtual IReadOnlyList<IInterceptor> CheckoutInterceptors => [];
    protected virtual Task BeforeFixtures(SqlConnection connection) => Task.CompletedTask;
    protected virtual Task AfterFixtures(SqlConnection connection) => Task.CompletedTask;
    public string Prefix => $"{FixtureTag}-{RunId:N}-";
    public CancellationToken Token => deadline.Token;
    internal WalletSqlFaults Faults { get; } = new();
    public DateTime Now => DateTime.UtcNow;

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable(AuthorizationVariable) != "1") return;
        Assert.True(Guid.TryParseExact(Environment.GetEnvironmentVariable(RunVariable), "D",
            out var id) && id != Guid.Empty, $"BLOCKED. A fresh nonempty {GateName} RunId is required.");
        Assert.False(SqlServerFactAttribute.Enabled, "BLOCKED. Legacy SQL Live targets a protected catalog.");
        RunId = id;

        try
        {
            lease = new SqlConnection(WalletSqlBaseline.ConnectionString(RunId));
            await lease.OpenAsync(Token);
            await WalletSqlBaseline.VerifySession(lease, Token);
            await AcquireLease();
            await WalletSqlBaseline.VerifyFingerprint(lease, Token);
            await WalletSqlBaseline.VerifyRecovery(lease, RunId, Token);
            await AssertNoOtherWork();
            await BeforeFixtures(lease);
            application = CreateHost(MainProfile);
            await application.StartAsync(Token);
            host = application.GetTestServer();
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await VerifyDataIsolation(db);
            (adminRole, userRole) = await EnsureRoles(db);
            ready = true;
            Console.WriteLine($"{GateName} live fixture initialized. RunId {RunId:D}");
        }
        catch
        {
            if (application is not null) await application.DisposeAsync();
            if (lease is not null) await lease.DisposeAsync();
            throw;
        }
    }

    private async Task AcquireLease()
    {
        foreach (var name in new[] { "GDP.WalletSandbox.GateB1", "GDP.WalletSandbox.GateC", "GDP.WalletSandbox.GateB2",
                     "GDP.WalletSandbox.GateD", "GDP.WalletSandbox.GateE", "GDP.WalletSandbox.Gate137A" })
        {
            await using var command = WalletSqlBaseline.Command(lease!, """
                DECLARE @out int;
                EXEC @out=sys.sp_getapplock @Resource=@resource, @LockMode=N'Exclusive',
                     @LockOwner=N'Session', @LockTimeout=0, @DbPrincipal=N'public';
                SELECT @out;
                """);
            command.Parameters.Add(new SqlParameter("@resource", name));
            Assert.InRange(Assert.IsType<int>(await command.ExecuteScalarAsync(Token)), 0, 1);
        }
    }

    private async Task AssertNoOtherWork()
    {
        const string sql = """
            SELECT COUNT(*) FROM (
              SELECT session_id AS id FROM sys.dm_exec_sessions WHERE is_user_process=1 AND session_id<>@@SPID AND database_id=44
              UNION SELECT session_id FROM sys.dm_exec_requests WHERE session_id<>@@SPID AND database_id=44 AND session_id>50
              UNION SELECT st.session_id FROM sys.dm_tran_session_transactions st
                JOIN sys.dm_tran_database_transactions dt ON dt.transaction_id=st.transaction_id
                WHERE dt.database_id=44 AND st.is_user_transaction=1 AND st.session_id<>@@SPID
              UNION SELECT l.request_session_id FROM sys.dm_tran_locks l
                JOIN sys.dm_exec_sessions s ON s.session_id=l.request_session_id
                WHERE s.is_user_process=1 AND l.resource_database_id=44 AND l.request_session_id<>@@SPID
            ) AS other;
            """;
        await using var command = WalletSqlBaseline.Command(lease!, sql);
        Assert.Equal(0, await command.ExecuteScalarAsync(Token));
    }

    private async Task VerifyDataIsolation(AppDbContext db)
    {
        // A subsequent run must name every previously authorized, retained run explicitly.
        var approved = (Environment.GetEnvironmentVariable("GDP_WALLET_SQL_RETAINED_RUN_IDS") ?? "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => Guid.ParseExact(value, "D")).ToHashSet();
        Assert.DoesNotContain(RunId, approved);
        var prefixes = approved.SelectMany(id => RetainedFixtureTags.Select(tag => $"{tag}-{id:N}-")).ToArray();
        var users = await db.Users.AsNoTracking().ToListAsync(Token);
        var roles = await db.Roles.AsNoTracking().ToListAsync(Token);
        var games = await db.Games.AsNoTracking().ToListAsync(Token);
        Assert.All(users, user => Assert.Contains(prefixes, prefix => user.UserName?.StartsWith(prefix, StringComparison.Ordinal) == true));
        Assert.All(games, game => Assert.Contains(prefixes, prefix => game.Slug.StartsWith(prefix, StringComparison.Ordinal)));
        Assert.All(roles, role =>
        {
            Assert.Contains(role.NormalizedName, new[] { "ADMIN", "USER" });
            Assert.Contains(approved, prior => role.ConcurrencyStamp == prior.ToString("D"));
        });
        Assert.Equal(0, await db.Database.SqlQuery<int>($"""
            SELECT CAST(
                (SELECT COUNT_BIG(*) FROM dbo.AspNetRoleClaims) +
                (SELECT COUNT_BIG(*) FROM dbo.AspNetUserClaims) +
                (SELECT COUNT_BIG(*) FROM dbo.AspNetUserLogins) +
                (SELECT COUNT_BIG(*) FROM dbo.AspNetUserTokens) +
                (SELECT COUNT_BIG(*) FROM dbo.Categories) +
                (SELECT COUNT_BIG(*) FROM dbo.GameCategories) +
                (SELECT COUNT_BIG(*) FROM dbo.GameMedia) +
                (SELECT COUNT_BIG(*) FROM dbo.UserWishlists)
            AS int) AS [Value]
            """).SingleAsync(Token));
        if (approved.Count == 0)
        {
            Assert.False(await db.Orders.AnyAsync(Token) || await db.OrderItems.AnyAsync(Token) ||
                await db.Payments.AnyAsync(Token) || await db.UserLibraries.AnyAsync(Token) ||
                await db.UserRoles.AnyAsync(Token) || await db.Wallets.AnyAsync(Token) ||
                await db.WalletOperations.AnyAsync(Token) || await db.WalletTransactions.AnyAsync(Token) ||
                await db.WalletTopupRequests.AnyAsync(Token), "BLOCKED. Expected an empty first-run Sandbox.");
        }
    }

    private async Task<(Guid Admin, Guid User)> EnsureRoles(AppDbContext db)
    {
        var roles = await db.Roles.ToDictionaryAsync(r => r.NormalizedName!, Token);
        foreach (var name in new[] { "Admin", "User" })
        {
            var key = name.ToUpperInvariant();
            if (roles.ContainsKey(key)) continue;
            var role = new IdentityRole<Guid>(name) { Id = Guid.NewGuid(), NormalizedName = key, ConcurrencyStamp = RunId.ToString("D") };
            roles.Add(key, role);
            db.Roles.Add(role);
        }
        await db.SaveChangesAsync(Token);
        return (roles["ADMIN"].Id, roles["USER"].Id);
    }

    internal int ConnectionAttempts => guard.Attempts;

    internal WebApplication CreateHost(WalletSqlHostProfile profile) =>
        testHost.Create(RunId, GateName.Replace(" ", "", StringComparison.Ordinal), profile, guard, Faults,
            CheckoutInterceptors);

    public HttpClient Client(Guid? actor = null, bool admin = false, DelegatingHandler? interceptor = null) =>
        testHost.Client(host!, actor, admin, interceptor);

    internal HttpClient Client(WebApplication application, Guid actor) => testHost.Client(application.GetTestServer(), actor);
    internal HttpClient ExpiredClient(Guid actor) => testHost.Client(host!, actor, expired: true);

    public AsyncServiceScope Scope()
    {
        Assert.True(ready && lease?.State == System.Data.ConnectionState.Open, "Wallet SQL fixture is not ready.");
        return host!.Services.CreateAsyncScope();
    }

    public async Task<T> Read<T>(Func<AppDbContext, Task<T>> read)
    {
        await using var scope = Scope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<Guid> Account(bool admin = false, bool active = true)
    {
        await using var scope = Scope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var name = Prefix + Guid.NewGuid().ToString("N");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = name, NormalizedUserName = name.ToUpperInvariant(),
            DisplayName = name, IsActive = active
        };
        db.Users.Add(user);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = admin ? adminRole : userRole });
        await db.SaveChangesAsync(Token);
        return user.Id;
    }

    internal async Task RevokeAdmin(Guid userId)
    {
        await Read(async db =>
        {
            Assert.Equal(1, await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE ur SET RoleId={userRole} FROM dbo.AspNetUserRoles ur JOIN dbo.AspNetUsers u ON u.Id=ur.UserId
                WHERE ur.UserId={userId} AND ur.RoleId={adminRole} AND u.UserName LIKE {Prefix + "%"}
                """, Token));
            return true;
        });
    }

    public async Task DisposeAsync()
    {
        try
        {
            if (ready && lease is not null)
            {
                await WalletSqlBaseline.VerifyFingerprint(lease, Token);
                await WalletSqlBaseline.VerifyRecovery(lease, RunId, Token);
                await Reconcile();
                await AfterFixtures(lease);
                Console.WriteLine($"{GateName} runtime sessions sampled: {guard.Sessions.Count}, ARITHABORT explicitly ON: {guard.Sessions.Count(s => s)}.");
            }
        }
        finally
        {
            if (application is not null) await application.DisposeAsync();
            if (lease is not null) await lease.DisposeAsync();
            ready = false;
            deadline.Dispose();
            if (RunId != Guid.Empty)
                Console.WriteLine($"{GateName} isolated host and SQL lease disposed. RunId {RunId:D}");
        }
    }

    private async Task Reconcile()
    {
        var audit = await Read(async db =>
        {
            var users = db.Users.AsNoTracking().Where(u => u.UserName!.StartsWith(Prefix)).Select(u => u.Id);
            var orders = db.Orders.AsNoTracking().Where(o => users.Contains(o.UserId)).Select(o => o.Id);
            var wallets = await db.Wallets.AsNoTracking().Where(w => users.Contains(w.UserId)).ToListAsync(Token);
            var walletIds = wallets.Select(w => w.Id).ToArray();
            var topups = await db.WalletTopupRequests.AsNoTracking().Where(t => walletIds.Contains(t.WalletId)).ToListAsync(Token);
            var ledger = await db.WalletTransactions.AsNoTracking().Where(t => walletIds.Contains(t.WalletId)).ToListAsync(Token);
            var operations = await db.WalletOperations.AsNoTracking().Where(o => users.Contains(o.ActorUserId)).ToListAsync(Token);
            var payments = await db.Payments.AsNoTracking().Where(p => orders.Contains(p.OrderId)).ToListAsync(Token);
            var topupById = topups.ToDictionary(t => t.Id);
            var operationById = operations.ToDictionary(o => o.Id);
            var paymentById = payments.ToDictionary(p => p.Id);
            foreach (var wallet in wallets)
            {
                decimal running = 0;
                long sequence = 0;
                foreach (var entry in ledger.Where(e => e.WalletId == wallet.Id).OrderBy(e => e.Sequence))
                {
                    Assert.Equal(++sequence, entry.Sequence);
                    Assert.Equal(running, entry.BalanceBefore);
                    Assert.True(entry.Amount > 0);
                    var operation = operationById[entry.WalletOperationId];
                    if (entry.Type == WalletTransactionType.TopupCredit)
                    {
                        var topup = topupById[entry.TopupRequestId!.Value];
                        Assert.Equal(wallet.Id, topup.WalletId);
                        Assert.Equal(WalletTopupStatus.Approved, topup.Status);
                        Assert.Equal(topup.Amount, entry.Amount);
                        Assert.Equal(topup.Id, operation.ResourceId);
                        Assert.Equal(topup.ReviewedByUserId, operation.ActorUserId);
                        running += entry.Amount;
                    }
                    else
                    {
                        var payment = paymentById[entry.PaymentId!.Value];
                        var owner = await db.Orders.Where(o => o.Id == payment.OrderId).Select(o => o.UserId).SingleAsync(Token);
                        Assert.Equal(wallet.UserId, owner);
                        Assert.Equal(wallet.UserId, operation.ActorUserId);
                        Assert.Equal(payment.Amount, entry.Amount);
                        running -= entry.Amount;
                    }
                    Assert.Equal(running, entry.BalanceAfter);
                    Assert.True(running >= 0);
                }
                Assert.Equal(sequence, wallet.LastSequence);
                Assert.Equal(running, wallet.Balance);
            }
            foreach (var topup in topups)
                Assert.Equal(topup.Status == WalletTopupStatus.Approved ? 1 : 0, ledger.Count(e => e.TopupRequestId == topup.Id));
            Assert.All(ledger.GroupBy(e => e.WalletOperationId), g => Assert.Single(g));
            Assert.All(ledger.Where(e => e.PaymentId.HasValue).GroupBy(e => e.PaymentId), g => Assert.Single(g));
            Assert.All(operations.GroupBy(o => (o.ActorUserId, o.Operation, o.IdempotencyKey)), g => Assert.Single(g));
            Assert.All(payments.Where(p => p.Status == PaymentStatus.Succeeded).GroupBy(p => p.OrderId), g => Assert.Single(g));
            return new
            {
                RunId, Users = await users.CountAsync(Token), Games = await db.Games.CountAsync(g => g.Slug.StartsWith(Prefix), Token),
                Orders = await orders.CountAsync(Token), Payments = payments.Count, Wallets = wallets.Count, Topups = topups.Count,
                Receipts = operations.Count, Ledger = ledger.Count, Credits = ledger.Count(e => e.Type == WalletTransactionType.TopupCredit),
                Debits = ledger.Count(e => e.Type == WalletTransactionType.PurchaseDebit), Balance = wallets.Sum(w => w.Balance)
            };
        });
        Console.WriteLine("WALLET SQL RECONCILIATION PASS " + JsonSerializer.Serialize(audit));
    }

    internal sealed class WalletSqlSessionGuard : DbConnectionInterceptor
    {
        private int attempts;
        public int Attempts => Volatile.Read(ref attempts);
        public ConcurrentBag<bool> Sessions { get; } = [];
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData data) =>
            throw new InvalidOperationException("Gate D uses only guarded async SQL connections.");

        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData data,
            CancellationToken cancellationToken = default) =>
            Sessions.Add(await WalletSqlBaseline.VerifySession(Assert.IsType<SqlConnection>(connection), cancellationToken));

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData data, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref attempts);
            var configured = new SqlConnectionStringBuilder(connection.ConnectionString);
            Assert.Equal(WalletSqlBaseline.Catalog, configured.InitialCatalog, ignoreCase: true);
            Assert.Equal("lpc:" + WalletSqlBaseline.Server, configured.DataSource, ignoreCase: true);
            return base.ConnectionOpeningAsync(connection, data, result, cancellationToken);
        }
    }
}
