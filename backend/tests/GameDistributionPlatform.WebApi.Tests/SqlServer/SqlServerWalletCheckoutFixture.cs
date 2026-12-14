using System.Text.Json;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

internal sealed class WalletCheckoutSqlFactAttribute : FactAttribute
{
    public const string Authorization = "GDP_WALLET_CHECKOUT_SQL_LIVE";
    public const string RunVariable = "GDP_WALLET_CHECKOUT_SQL_RUN_ID";

    public WalletCheckoutSqlFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(Authorization) != "1")
            Skip = $"NOT RUN. Set {Authorization}=1 and supply {RunVariable} for Gate 13.7A.";
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WalletCheckoutSqlCollection : ICollectionFixture<SqlServerWalletCheckoutFixture>
{
    public const string Name = "Wallet Checkout SQL Server Live";
}

public sealed class SqlServerWalletCheckoutFixture : SqlServerWalletFixture
{
    private static readonly Dictionary<string, int> ProtectedCatalogs = new()
    {
        ["GameDistributionPlatformDb"] = 30,
        ["GameDistributionPlatform_Test"] = 33,
        ["GameDistributionPlatform_Demo"] = 42,
        ["GameDistributionPlatform_Demo_RestoreCheck"] = 43,
        [WalletSqlBaseline.RestoreCatalog] = 45
    };

    private static readonly (string Name, string[] Key)[] Tables =
    [
        ("AspNetRoles", ["Id"]), ("AspNetUsers", ["Id"]), ("AspNetUserRoles", ["UserId", "RoleId"]),
        ("AspNetRoleClaims", ["Id"]), ("AspNetUserClaims", ["Id"]),
        ("AspNetUserLogins", ["LoginProvider", "ProviderKey"]), ("AspNetUserTokens", ["UserId", "LoginProvider", "Name"]),
        ("Categories", ["Id"]), ("Games", ["Id"]), ("GameCategories", ["GameId", "CategoryId"]), ("GameMedia", ["Id"]),
        ("Orders", ["Id"]), ("OrderItems", ["Id"]), ("Payments", ["Id"]), ("UserLibraries", ["Id"]),
        ("UserWishlists", ["UserId", "GameId"]), ("Wallets", ["Id"]), ("WalletTopupRequests", ["Id"]),
        ("WalletOperations", ["Id"]), ("WalletTransactions", ["Id"])
    ];

    private Dictionary<string, Dictionary<string, string>> retained = new();
    private string[] protectedBefore = [];

    protected override string FixtureTag => "wc";
    protected override string GateName => "Gate 13.7A";
    protected override string AuthorizationVariable => WalletCheckoutSqlFactAttribute.Authorization;
    protected override string RunVariable => WalletCheckoutSqlFactAttribute.RunVariable;
    protected override string[] RetainedFixtureTags => ["wd", "we", "wc"];
    internal override WalletSqlHostProfile MainProfile => new(RefreshIdentity: true, Checkout: true);
    internal CheckoutSqlTrace Trace { get; } = new();
    internal override IReadOnlyList<IInterceptor> CheckoutInterceptors => [Trace.Commands, Trace.Transactions];

    protected override async Task BeforeFixtures(SqlConnection connection)
    {
        var systemDrive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        Assert.True(systemDrive.AvailableFreeSpace >= 128 * 1024 * 1024, "BLOCKED. Insufficient fixture disk headroom.");
        retained = await ReadRows(connection);
        foreach (var prefix in new[] { "wd-378cf4b637d7440dbf2a53cb1f162458-", "wd-9fb179bcb3e34841a97a96c84b918126-",
                     "we-b37e30e6f94242839512e9ce4d44741c-" })
            Assert.Contains(retained["AspNetUsers"].Values, row => row.Contains(prefix, StringComparison.Ordinal));
        Assert.Equal(2, retained["AspNetRoles"].Count);
        protectedBefore = await ProtectedSnapshot(connection);
        Console.WriteLine("CHECKOUT PRE-WRITE AUDIT PASS " + JsonSerializer.Serialize(
            retained.ToDictionary(table => table.Key, table => table.Value.Count)));
    }

    protected override async Task AfterFixtures(SqlConnection connection)
    {
        var after = await ReadRows(connection);
        foreach (var (table, rows) in retained)
        foreach (var (key, row) in rows)
            Assert.True(after[table].TryGetValue(key, out var actual) && actual == row,
                $"A retained row changed in {table}.");
        Assert.Equal(protectedBefore, await ProtectedSnapshot(connection));
        Console.WriteLine("CHECKOUT RETAINED AND PROTECTED AUDIT PASS " + JsonSerializer.Serialize(
            after.ToDictionary(table => table.Key, table => new { Count = table.Value.Count,
                Added = table.Value.Count - retained[table.Key].Count })));
        await ReconcileCheckout();
    }

    private async Task<Dictionary<string, Dictionary<string, string>>> ReadRows(SqlConnection connection)
    {
        var result = new Dictionary<string, Dictionary<string, string>>();
        foreach (var (name, key) in Tables)
        {
            await using var command = WalletSqlBaseline.Command(connection,
                $"SELECT (SELECT * FROM dbo.[{name}] ORDER BY {string.Join(",", key.Select(k => $"[{k}]"))} FOR JSON PATH, INCLUDE_NULL_VALUES);");
            using var rows = JsonDocument.Parse(await command.ExecuteScalarAsync(Token) as string ?? "[]");
            result.Add(name, rows.RootElement.EnumerateArray().ToDictionary(
                row => string.Join('|', key.Select(k => row.GetProperty(k).GetRawText())), row => row.GetRawText()));
        }
        return result;
    }

    private async Task<string[]> ProtectedSnapshot(SqlConnection connection)
    {
        var snapshots = new List<string>();
        foreach (var (catalog, id) in ProtectedCatalogs)
        {
            await using var command = WalletSqlBaseline.Command(connection, $"""
                SELECT (SELECT d.database_id, d.state_desc, d.compatibility_level, d.recovery_model_desc,
                    d.is_read_committed_snapshot_on, d.is_read_only, d.user_access_desc, r.database_guid,
                    JSON_QUERY((SELECT file_id,physical_name,size,growth,max_size FROM sys.master_files
                        WHERE database_id=d.database_id ORDER BY file_id FOR JSON PATH)) AS files,
                    JSON_QUERY((SELECT MigrationId,ProductVersion FROM [{catalog}].dbo.__EFMigrationsHistory
                        ORDER BY MigrationId FOR JSON PATH)) AS migrations
                    FROM sys.databases d JOIN sys.database_recovery_status r ON r.database_id=d.database_id
                    WHERE d.name=@catalog AND d.database_id=@id FOR JSON PATH, WITHOUT_ARRAY_WRAPPER);
                """);
            command.Parameters.AddWithValue("@catalog", catalog);
            command.Parameters.AddWithValue("@id", id);
            var snapshot = await command.ExecuteScalarAsync(Token) as string;
            Assert.False(string.IsNullOrWhiteSpace(snapshot), $"No read-only identity snapshot for {catalog}.");
            snapshots.Add(snapshot!);
        }
        return snapshots.ToArray();
    }

    internal async Task ReconcileCheckout()
    {
        var inventory = await Read(async db =>
        {
            var users = db.Users.AsNoTracking().Where(user => user.UserName!.StartsWith(Prefix)).Select(user => user.Id);
            var orders = await db.Orders.AsNoTracking().Where(o => users.Contains(o.UserId)).Include(o => o.Items)
                .Include(o => o.Payments).AsSplitQuery().ToListAsync(Token);
            var wallets = await db.Wallets.AsNoTracking().Where(w => users.Contains(w.UserId)).ToListAsync(Token);
            var walletIds = wallets.Select(w => w.Id).ToArray();
            var ledger = await db.WalletTransactions.AsNoTracking().Where(t => walletIds.Contains(t.WalletId)).ToListAsync(Token);
            var operations = await db.WalletOperations.AsNoTracking().Where(o => users.Contains(o.ActorUserId) &&
                o.Operation == WalletOperationType.WalletCheckout).ToListAsync(Token);
            var ownership = await db.UserLibraries.AsNoTracking().Where(l => users.Contains(l.UserId)).ToListAsync(Token);
            var purchases = ledger.Where(d => d.Type == WalletTransactionType.PurchaseDebit).ToArray();
            var paidViaWallet = 0;

            foreach (var wallet in wallets)
            {
                decimal balance = 0;
                long sequence = 0;
                foreach (var entry in ledger.Where(t => t.WalletId == wallet.Id).OrderBy(t => t.Sequence))
                {
                    Assert.Equal(++sequence, entry.Sequence);
                    Assert.Equal(balance, entry.BalanceBefore);
                    Assert.True(entry.Amount > 0);
                    balance += entry.Type == WalletTransactionType.TopupCredit ? entry.Amount : -entry.Amount;
                    Assert.Equal(balance, entry.BalanceAfter);
                    Assert.True(balance >= 0);
                }
                Assert.Equal(balance, wallet.Balance);
                Assert.Equal(sequence, wallet.LastSequence);
            }

            foreach (var order in orders)
            {
                var succeeded = order.Payments.Where(p => p.Status == PaymentStatus.Succeeded).ToArray();
                Assert.InRange(succeeded.Length, 0, 1);
                if (succeeded.Length > 0)
                {
                    Assert.Equal(OrderStatus.Paid, order.Status);
                    var item = Assert.Single(order.Items);
                    Assert.Single(ownership, l => l.OrderItemId == item.Id && l.UserId == order.UserId);
                }
                foreach (var payment in succeeded.Where(p => p.Method == PaymentMethod.Wallet))
                {
                    paidViaWallet++;
                    Assert.Equal(OrderStatus.Paid, order.Status);
                    Assert.NotNull(order.PaidAt);
                    Assert.Equal(order.TotalAmount, payment.Amount);
                    Assert.Equal("VND", payment.Currency);
                    Assert.Equal(order.Currency, payment.Currency);
                    var debit = Assert.Single(purchases, d => d.PaymentId == payment.Id);
                    Assert.Equal(payment.Amount, debit.Amount);
                    Assert.Equal(order.UserId, Assert.Single(wallets, w => w.Id == debit.WalletId).UserId);
                    var receipt = Assert.Single(operations, o => o.Id == debit.WalletOperationId);
                    Assert.Equal(payment.Id, receipt.ResourceId);
                    Assert.Equal(order.UserId, receipt.ActorUserId);
                    Assert.Equal(200, receipt.HttpStatus);
                    var item = Assert.Single(order.Items);
                    var grant = Assert.Single(ownership, l => l.GameId == item.GameId && l.UserId == order.UserId);
                    Assert.Equal(item.Id, grant.OrderItemId);
                }
            }
            Assert.Equal(paidViaWallet, purchases.Length);
            Assert.Equal(paidViaWallet, operations.Count);
            Assert.All(purchases.GroupBy(d => d.PaymentId), group => Assert.Single(group));
            Assert.All(ledger.GroupBy(d => d.WalletOperationId), group => Assert.Single(group));
            Assert.All(ledger.Where(d => d.TopupRequestId.HasValue).GroupBy(d => d.TopupRequestId), group => Assert.Single(group));
            Assert.All(operations.GroupBy(o => (o.ActorUserId, o.IdempotencyKey)), group => Assert.Single(group));
            Assert.All(ownership.GroupBy(l => (l.UserId, l.GameId)), group => Assert.Single(group));
            return new { RunId, Users = await users.CountAsync(Token), Orders = orders.Count, WalletPayments = paidViaWallet,
                Pending = orders.Count(o => o.Status == OrderStatus.Pending), Wallets = wallets.Count, Debits = purchases.Length,
                Ownership = ownership.Count, DebitTotal = purchases.Sum(d => d.Amount) };
        });
        Console.WriteLine("CHECKOUT ORDER/LEDGER/OWNERSHIP PASS " + JsonSerializer.Serialize(inventory));
    }
}
