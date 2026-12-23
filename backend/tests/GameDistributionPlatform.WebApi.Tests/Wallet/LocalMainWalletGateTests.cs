using System.Data.Common;
using System.Net;
using System.Reflection;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.WebApi.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.WalletTests;

public sealed class LocalMainWalletGateTests
{
    private static readonly Assembly WebApi = typeof(WalletFeatureGate).Assembly;
    private static readonly Type Policy = WebApi.GetType("GameDistributionPlatform.WebApi.Hosting.LocalMainWalletHosting", true)!;
    private const string Main = "GameDistributionPlatformDb";
    private const string Approved = "Server=lpc:LAPTOP-UI1V2NBG;Database=GameDistributionPlatformDb;Integrated Security=true";

    [Theory]
    [InlineData("Testing", false, false)]
    [InlineData("Production", false, false)]
    [InlineData("Development", true, false)]
    [InlineData("Development", false, true)]
    public void MainModeRejectsUnapprovedHosts(string environment, bool publishedDemo, bool forwarding)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration["Wallet:LocalMainDevelopment"] = "true";
        builder.Configuration["ConnectionStrings:DefaultConnection"] = Approved;
        var configure = Policy.GetMethod("Configure", BindingFlags.NonPublic | BindingFlags.Static)!;
        var error = Assert.Throws<TargetInvocationException>(() => configure.Invoke(null, [builder, publishedDemo, forwarding]));
        Assert.IsType<InvalidOperationException>(error.InnerException);
    }

    [Theory]
    [InlineData(Approved, true)]
    [InlineData("Server=tcp:LAPTOP-UI1V2NBG;Database=GameDistributionPlatformDb;Integrated Security=true", false)]
    [InlineData("Server=lpc:LAPTOP-UI1V2NBG;Database=GameDistributionPlatform_Test;Integrated Security=true", false)]
    [InlineData(Approved + ";AttachDBFilename=C:\\fixture.mdf", false)]
    [InlineData(Approved + ";MultipleActiveResultSets=true", false)]
    public void OnlyPinnedWindowsConnectionIsAllowed(string connection, bool expected)
    {
        var validate = Policy.GetMethod("AllowsConnection", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.Equal(expected, validate.Invoke(null, [connection]));
    }

    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1", "localhost", true)]
    [InlineData("127.0.0.1", "10.0.0.10", "localhost", false)]
    [InlineData("10.0.0.10", "127.0.0.1", "localhost", false)]
    [InlineData("127.0.0.1", "127.0.0.1", "example.test", false)]
    public void MainModeUsesBothSocketAddresses(string local, string remote, string host, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Connection.LocalIpAddress = IPAddress.Parse(local);
        context.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        context.Request.Host = new HostString(host);
        var validate = Policy.GetMethod("IsLoopbackRequest", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.Equal(expected, validate.Invoke(null, [context]));
    }

    [Theory]
    [InlineData(false, false, Main, "wallet_unavailable")]
    [InlineData(true, false, Main, "wallet_not_ready")]
    [InlineData(true, true, Main, "wallet_not_ready")]
    [InlineData(true, true, "GameDistributionPlatform_Test", "wallet_not_ready")]
    [InlineData(true, false, "GameDistributionPlatform_Demo", "wallet_not_ready")]
    [InlineData(true, false, "GameDistributionPlatform_Demo_RestoreCheck", "wallet_not_ready")]
    [InlineData(true, false, "GameDistributionPlatform_WalletSandbox_RestoreCheck", "wallet_not_ready")]
    public async Task DenialsOccurBeforeOpeningSql(bool enabled, bool mainMode, string catalog, string code)
    {
        var intercept = new ConnectionProbe();
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        builder.UseSqlServer($"Server=tcp:127.0.0.1,1;Initial Catalog={catalog};Integrated Security=true;Connect Timeout=1")
            .AddInterceptors(intercept);
        await using var db = new AppDbContext(builder.Options);
        var options = new WalletOptions
        {
            Enabled = enabled, AllowedCatalog = catalog, AllowedServer = "LAPTOP-UI1V2NBG", LimitsApproved = true,
            MinimumTopup = 10_000, MaximumTopup = 100_000, MaximumCredit24Hours = 100_000, MaximumBalance = 200_000,
            SchemaMigrationId = "20261211004923_EnforceSingleSucceededPaymentPerOrder"
        };
        var safetyType = WebApi.GetType("GameDistributionPlatform.WebApi.Hosting.WalletHostSafety", true)!;
        var host = Activator.CreateInstance(safetyType, true, false, mainMode)!;
        var guardType = WebApi.GetType("GameDistributionPlatform.WebApi.Hosting.SqlServerWalletDatabaseGuard", true)!;
        var guard = (IWalletDatabaseGuard)Activator.CreateInstance(guardType, options, host)!;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var error = await Assert.ThrowsAsync<WalletException>(() => guard.VerifyAsync(db, deadline.Token));
        Assert.Equal(code, error.Code);
        Assert.Equal(0, intercept.Opening);
    }

    [Fact]
    public void SchemaCheckMatchesCurrentWalletTransactionColumnCount()
    {
        var guardType = WebApi.GetType("GameDistributionPlatform.WebApi.Hosting.SqlServerWalletDatabaseGuard", true)!;
        var schemaCheck = (string)guardType.GetField("SchemaCheck", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        Assert.Contains("('dbo.WalletTransactions',        'SELECT', 12)", schemaCheck);
    }

    private sealed class ConnectionProbe : DbConnectionInterceptor
    {
        public int Opening { get; private set; }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Opening++;
            throw new InvalidOperationException("Offline test attempted to open SQL Server.");
        }
    }
}
