using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Tests.AuthService.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameDistributionPlatform.Infrastructure.Tests.WalletTests;

public sealed class WalletMappingTests
{
    [Fact]
    public void SqlServerModelGeneratesRequiredConstraintsOffline()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=tcp:127.0.0.1,1;Database=WalletOfflineModel;Integrated Security=True;Connect Timeout=1")
            .Options;
        using var db = new AppDbContext(options);

        var script = db.Database.GenerateCreateScript();
        Assert.Contains("[RowVersion] rowversion", script);
        Assert.Contains("[RequestHash] binary(32)", script);
        Assert.Contains("[Balance] decimal(18,2)", script);
        Assert.Contains("CREATE UNIQUE INDEX [IX_Wallets_UserId_Currency]", script);
        Assert.Contains("CREATE UNIQUE INDEX [IX_WalletOperations_ActorUserId_Operation_IdempotencyKey]", script);
        Assert.Contains("CREATE UNIQUE INDEX [IX_WalletTransactions_WalletId_Sequence]", script);
        Assert.Contains("CREATE UNIQUE INDEX [IX_WalletTransactions_WalletOperationId]", script);
        Assert.Contains("WHERE [TopupRequestId] IS NOT NULL", script);
        Assert.Contains("WHERE [PaymentId] IS NOT NULL", script);
        Assert.Contains("CONSTRAINT [FK_WalletTransactions_WalletTopupRequests_WalletId_TopupRequestId]", script);
        Assert.Contains("FOREIGN KEY ([WalletId], [TopupRequestId]) REFERENCES [dbo].[WalletTopupRequests] ([WalletId], [Id])", script);

        var walletEntities = new[] { typeof(Wallet), typeof(WalletTopupRequest), typeof(WalletTransaction), typeof(WalletOperation) };
        Assert.All(walletEntities.SelectMany(type => db.Model.FindEntityType(type)!.GetForeignKeys()),
            foreignKey => Assert.Equal(DeleteBehavior.NoAction, foreignKey.DeleteBehavior));
    }

    [Fact]
    public async Task SqlServerWriterRefusesToRunAgainstSqlite()
    {
        using var fixture = new SqliteAuthTestDb();
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var writer = new SqlServerWalletBalanceWriter();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.DebitAsync(db, Guid.NewGuid(), Guid.NewGuid(), 10m, DateTime.UtcNow, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            writer.CreditAsync(db, Guid.NewGuid(), Guid.NewGuid(), 10m, 100m, DateTime.UtcNow, default));
        Assert.Empty(await db.Wallets.ToListAsync());
    }
}
