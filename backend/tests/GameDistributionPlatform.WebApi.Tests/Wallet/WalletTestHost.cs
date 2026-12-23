using System.Data.Common;
using System.Net.Http.Headers;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.WalletTests;

internal sealed class WalletTestHost(
    bool enabled = true,
    bool useFakeGuard = true,
    bool checkoutReady = true,
    bool allowSelfReviewInLocalDev = false)
    : CustomWebApplicationFactory
{
    protected override bool IndependentConnections => true;

    public WalletWriteFault WriteFault { get; } = new();
    public WalletCommitFault CommitFault { get; } = new();
    public WalletTestClock Clock { get; } = new();

    protected override Dictionary<string, string?> GetTestSettings()
    {
        var settings = base.GetTestSettings();
        settings["Wallet:Enabled"] = enabled.ToString();
        settings["Wallet:LimitsApproved"] = "true";
        settings["Wallet:MinimumTopup"] = "10000";
        settings["Wallet:MaximumTopup"] = "5000000";
        settings["Wallet:MaximumCredit24Hours"] = "10000000";
        settings["Wallet:MaximumBalance"] = "20000000";
        settings["Wallet:AllowedServer"] = "OfflineFixture";
        settings["Wallet:AllowedCatalog"] = "WalletOfflineFixture";
        settings["Wallet:SchemaMigrationId"] = "WalletOfflineFixture";
        return settings;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<AppDbContext>(options => options.AddInterceptors(WriteFault, CommitFault));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            if (allowSelfReviewInLocalDev)
            {
                services.RemoveAll<GameDistributionPlatform.Application.Wallet.WalletOptions>();
                services.AddScoped(_ => new GameDistributionPlatform.Application.Wallet.WalletOptions
                {
                    Enabled = enabled,
                    LimitsApproved = true,
                    MinimumTopup = 10_000m,
                    MaximumTopup = 5_000_000m,
                    MaximumCredit24Hours = 10_000_000m,
                    MaximumBalance = 20_000_000m,
                    AllowedServer = "OfflineFixture",
                    AllowedCatalog = "WalletOfflineFixture",
                    SchemaMigrationId = "WalletOfflineFixture",
                    LocalMainDevelopment = true,
                    AllowSelfReviewInLocalDevelopment = true,
                });
            }
            if (enabled && useFakeGuard)
            {
                services.RemoveAll<IWalletDatabaseGuard>();
                services.AddScoped<IWalletDatabaseGuard>(_ => new FixtureWalletGuard(checkoutReady));
                services.RemoveAll<IWalletBalanceWriter>();
                services.AddScoped<IWalletBalanceWriter, FixtureWalletBalanceWriter>();
            }
        });
    }

    public async Task<Guid> CreateAccountAsync(string role = "User", bool active = true)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = new ApplicationUser { UserName = $"fixture-{Guid.NewGuid():N}", IsActive = active };
        db.Users.Add(user);
        var roleId = await db.Roles.Where(row => row.Name == role).Select(row => row.Id).SingleAsync();
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = roleId });
        await db.SaveChangesAsync();
        return user.Id;
    }

    public HttpClient For(Guid userId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            IntegrationTestHelper.CreateTestJwtToken(userId: userId));
        return client;
    }

    public async Task WithDb(Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(db.Database.IsSqlite());
        await action(db);
    }

    private sealed class FixtureWalletGuard(bool checkoutReady) : IWalletDatabaseGuard
    {
        public Task VerifyAsync(AppDbContext db, CancellationToken cancellationToken)
        {
            Assert.True(db.Database.IsSqlite());
            Assert.Contains("Mode=Memory", db.Database.GetDbConnection().ConnectionString);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task VerifyCheckoutAsync(AppDbContext db, CancellationToken cancellationToken)
        {
            if (!checkoutReady) throw WalletException.Unavailable();
            return VerifyAsync(db, cancellationToken);
        }
    }

    private sealed class FixtureWalletBalanceWriter : IWalletBalanceWriter
    {
        public async Task<WalletBalanceChange> CreditAsync(AppDbContext db, Guid walletId, Guid userId,
            decimal amount, decimal maximumBalance, DateTime nowUtc, CancellationToken cancellationToken)
        {
            Assert.True(db.Database.IsSqlite());
            Assert.NotNull(db.Database.CurrentTransaction);
            Assert.Empty(db.ChangeTracker.Entries<Wallet>());
            var wallet = await db.Wallets.AsNoTracking().SingleAsync(
                row => row.Id == walletId && row.UserId == userId && row.Status == WalletStatus.Active, cancellationToken);
            var after = wallet.Balance + amount;
            if (after > maximumBalance)
                throw WalletException.Conflict("wallet_balance_limit", "This credit would exceed the balance limit.");

            return await WriteAsync(db, wallet, after, nowUtc, cancellationToken);
        }

        public async Task<WalletBalanceChange> DebitAsync(AppDbContext db, Guid walletId, Guid userId, decimal amount,
            DateTime nowUtc, CancellationToken cancellationToken)
        {
            Assert.True(db.Database.IsSqlite());
            Assert.NotNull(db.Database.CurrentTransaction);
            Assert.Empty(db.ChangeTracker.Entries<Wallet>());
            var wallet = await db.Wallets.AsNoTracking().SingleAsync(
                row => row.Id == walletId && row.UserId == userId && row.Currency == Wallet.Vnd, cancellationToken);
            if (wallet.Status != WalletStatus.Active) throw WalletException.Conflict("wallet_frozen", "Wallet is not active.");
            if (wallet.Balance < amount) throw WalletException.Conflict("insufficient_funds", "Wallet balance is insufficient.");
            return await WriteAsync(db, wallet, wallet.Balance - amount, nowUtc, cancellationToken);
        }

        private static async Task<WalletBalanceChange> WriteAsync(AppDbContext db, Wallet wallet, decimal after,
            DateTime nowUtc, CancellationToken cancellationToken)
        {
            var sequence = wallet.LastSequence + 1;
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "Wallets" SET "Balance" = {after}, "LastSequence" = {sequence}, "UpdatedAtUtc" = {nowUtc}
                WHERE "Id" = {wallet.Id}
                """, cancellationToken);
            Assert.Equal(1, affected);
            return new(wallet.Balance, after, sequence, nowUtc);
        }

    }
}

internal sealed class WalletTestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 11, 3, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed class WalletWriteFault : DbCommandInterceptor
{
    public string? Table { get; set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (Table is { } table && command.CommandText.Contains($"INSERT INTO \"{table}\"", StringComparison.Ordinal))
        {
            Table = null;
            throw new InvalidOperationException("Fixture interrupted a wallet insert.");
        }
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}

internal sealed class WalletCommitFault : DbTransactionInterceptor
{
    public bool LoseAcknowledgement { get; set; }
    public bool CancelBeforeCommit { get; set; }
    public DbContext? InterruptedContext { get; private set; }

    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (LoseAcknowledgement)
        {
            LoseAcknowledgement = false;
            InterruptedContext = eventData.Context;
            throw new TimeoutException("Fixture lost the commit acknowledgement.");
        }
        return base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
    }

    public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
        TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (CancelBeforeCommit)
        {
            CancelBeforeCommit = false;
            InterruptedContext = eventData.Context;
            throw new OperationCanceledException("Fixture interrupted commit.");
        }
        return base.TransactionCommittingAsync(transaction, eventData, result, cancellationToken);
    }
}
