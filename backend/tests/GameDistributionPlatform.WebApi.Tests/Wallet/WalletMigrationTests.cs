using System.Net;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.WebApi.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.WalletTests;

public sealed class WalletMigrationTests
{
    [Fact]
    public async Task AdminWalletRoutesRemainDisabledAfterMappingChanges()
    {
        using var host = new WalletTestHost(enabled: false);
        using var admin = host.For(await host.CreateAccountAsync("Admin"));
        using var response = await admin.GetAsync("/api/v1/admin/wallet/topups");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("wallet_unavailable", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DesignTimeFactoryRejectsBothConnectionOpeningPaths()
    {
        await using var db = new OfflineAppDbContextFactory().CreateDbContext([]);
        Assert.True(db.Database.IsSqlServer());
        Assert.Contains("offline", Assert.Throws<InvalidOperationException>(() => db.Database.OpenConnection()).Message);
        Assert.Contains("offline", (await Assert.ThrowsAsync<InvalidOperationException>(() =>
            db.Database.OpenConnectionAsync())).Message);
    }

    [Fact]
    public void WalletFoundationOnlyCreatesWalletObjectsAndRollbackOnlyDropsWalletTables()
    {
        using var db = new OfflineAppDbContextFactory().CreateDbContext([]);
        var migrations = db.GetService<IMigrationsAssembly>();
        var ids = migrations.Migrations.Keys.ToArray();
        var foundationId = ids.Single(id => id.EndsWith("_AddWalletFoundation", StringComparison.Ordinal));
        var foundationIndex = Array.IndexOf(ids, foundationId);
        Assert.EndsWith("_AddUserWishlists", ids[foundationIndex - 1]);
        Assert.EndsWith("_EnforceSingleSucceededPaymentPerOrder", ids[foundationIndex + 1]);
        Assert.False(db.Database.HasPendingModelChanges());

        var migration = migrations.CreateMigration(migrations.Migrations[foundationId], db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToDictionary(table => table.Name);
        Assert.Equal(new[] { "WalletOperations", "WalletTopupRequests", "WalletTransactions", "Wallets" },
            tables.Keys.Order(StringComparer.Ordinal));
        Assert.All(migration.UpOperations, operation =>
            Assert.True(operation is CreateTableOperation ||
                        operation is CreateIndexOperation index && index.Schema == "dbo" && tables.ContainsKey(index.Table)));
        Assert.All(tables.Values, table =>
        {
            Assert.Equal("dbo", table.Schema);
            Assert.NotNull(table.PrimaryKey);
            Assert.All(table.Columns, column =>
            {
                Assert.Null(column.DefaultValue);
                Assert.Null(column.DefaultValueSql);
            });
            Assert.All(table.ForeignKeys, key => Assert.Equal(ReferentialAction.NoAction, key.OnDelete));
        });
        Assert.Equal(8, tables.Values.Sum(table => table.ForeignKeys.Count));
        Assert.Equal(11, tables.Values.Sum(table => table.CheckConstraints.Count));
        Assert.True(tables["Wallets"].Columns.Single(column => column.Name == "RowVersion").IsRowVersion);
        Assert.Equal("binary(32)", tables["WalletOperations"].Columns.Single(column => column.Name == "RequestHash").ColumnType);

        var down = migration.DownOperations.Select(Assert.IsType<DropTableOperation>).ToArray();
        Assert.All(down, table => Assert.Equal("dbo", table.Schema));
        Assert.Equal(tables.Keys.Order(), down.Select(table => table.Name).Order());
        Assert.Equal("WalletTransactions", down[0].Name);
    }

    [Fact]
    public void PaymentMigrationOnlyIndexesSucceededOrdersAcrossMethods()
    {
        using var db = new OfflineAppDbContextFactory().CreateDbContext([]);
        var migrations = db.GetService<IMigrationsAssembly>();
        var paymentMigration = migrations.Migrations.Single(entry =>
            entry.Key.EndsWith("_EnforceSingleSucceededPaymentPerOrder", StringComparison.Ordinal));
        var migration = migrations.CreateMigration(paymentMigration.Value, db.Database.ProviderName!);
        var up = Assert.IsType<CreateIndexOperation>(Assert.Single(migration.UpOperations));
        Assert.Equal("Payments", up.Table);
        Assert.Equal("IX_Payments_OrderId_Succeeded", up.Name);
        Assert.Equal(new[] { "OrderId" }, up.Columns);
        Assert.True(up.IsUnique);
        Assert.Equal("[Status] = 1", up.Filter);
        Assert.Equal(1, (int)PaymentStatus.Succeeded);
        var down = Assert.IsType<DropIndexOperation>(Assert.Single(migration.DownOperations));
        Assert.Equal(up.Name, down.Name);
        Assert.Equal(up.Table, down.Table);
    }
}
