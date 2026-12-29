using System.Net;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Security;

public sealed class DeploymentStartupTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Testing", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    public async Task StartupAndRestartOnlySeedLocalEnvironments(string environment, bool seeds)
    {
        var connectionString = $"Data Source=deployment-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False";
        await using var anchor = new SqliteConnection(connectionString);
        await anchor.OpenAsync();

        // Hai host khởi động độc lập trên cùng database fixture để kiểm tra cả restart.
        for (var restart = 0; restart < 2; restart++)
        {
            using var factory = new DeploymentTestFactory(environment, fixtureDatabase: connectionString);
            using var client = factory.CreateApiClient();
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(db.Database.IsSqlite());
            Assert.Equal(seeds ? 2 : 0, await db.Roles.CountAsync());
            Assert.Equal(seeds ? SeedConstants.DefaultCategories.Count : 0, await db.Categories.CountAsync());
            Assert.Empty(await db.Users.ToListAsync());

            using var openApi = await client.GetAsync("/openapi/v1.json");
            Assert.Equal(environment == "Development" ? HttpStatusCode.OK : HttpStatusCode.NotFound, openApi.StatusCode);
        }
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void DeployedHostRejectsBootstrapConfigurationWithoutEchoingValues(string environment)
    {
        const string fixtureMarker = "TestOnly-Bootstrap-Marker";
        using var factory = new DeploymentTestFactory(environment, new Dictionary<string, string?>
        {
            ["BootstrapAdmin:Password"] = fixtureMarker
        });
        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateApiClient());
        Assert.Contains("BootstrapAdmin", error.Message);
        Assert.DoesNotContain(fixtureMarker, error.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("api.example.test;0.0.0.0")]
    [InlineData("[::]")]
    [InlineData("*.example.test")]
    [InlineData("https://api.example.test")]
    [InlineData("api.example.test:443")]
    public void DeployedHostRequiresExplicitAllowedHosts(string hosts)
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?> { ["AllowedHosts"] = hosts });
        Assert.Contains("AllowedHosts", Assert.Throws<InvalidOperationException>(() => factory.CreateApiClient()).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Password=TestOnly-Db-Marker;broken-connection-string")]
    [InlineData("Server=tcp:127.0.0.1,1;Integrated Security=True")]
    [InlineData("Server=tcp:127.0.0.1,1;Database=GameDistributionPlatformDb;Integrated Security=True")]
    [InlineData("Server=tcp:127.0.0.1,1;Database=GameDistributionPlatform_Test;Integrated Security=True")]
    [InlineData("Server=tcp:127.0.0.1,1;Database=IsolatedFixture;TrustServerCertificate=True")]
    [InlineData("Server=tcp:127.0.0.1,1;Database=IsolatedFixture;Encrypt=False")]
    public void DeployedHostRejectsUnsafeSqlConfigWithoutEchoingCredentials(string connection)
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connection
        });
        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateApiClient());
        Assert.Contains("ConnectionStrings:DefaultConnection", error.Message);
        Assert.DoesNotContain("TestOnly-Db-Marker", error.ToString());
    }

    [Theory]
    [InlineData("Jwt:Issuer", "")]
    [InlineData("Jwt:Audience", "")]
    [InlineData("Jwt:SigningKey", "")]
    [InlineData("Jwt:SigningKey", "TestOnly-Invalid-Jwt-Marker")]
    [InlineData("Jwt:SigningKey", "dGVzdA==")]
    [InlineData("Jwt:ExpiryMinutes", "0")]
    public void ProductionRejectsInvalidJwtConfigurationWithoutRevealingKey(string key, string value)
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?> { [key] = value });
        var error = Record.Exception(() => factory.CreateApiClient());
        Assert.NotNull(error);
        Assert.True(error is InvalidOperationException or OptionsValidationException, error.Message);
        Assert.Contains(key, error.Message);
        Assert.DoesNotContain("TestOnly-Invalid-Jwt-Marker", error.ToString());
    }

    [Theory]
    [InlineData("ReverseProxy:Enabled", "true", "ít nhất một")]
    [InlineData("ReverseProxy:KnownProxies:0", "invalid-address", "KnownProxies")]
    [InlineData("ReverseProxy:KnownProxies:0", "0.0.0.0", "KnownProxies")]
    [InlineData("ReverseProxy:KnownNetworks:0", "192.0.2.10/24", "KnownNetworks")]
    [InlineData("ReverseProxy:KnownNetworks:0", "0.0.0.0/0", "KnownNetworks")]
    [InlineData("ReverseProxy:KnownNetworks:0", "::/0", "KnownNetworks")]
    [InlineData("ReverseProxy:ForwardLimit", "0", "ForwardLimit")]
    [InlineData("ReverseProxy:ForwardLimit", "11", "ForwardLimit")]
    [InlineData("ForwardedHeaders_Enabled", "true", "ForwardedHeaders_Enabled")]
    public void InvalidProxyConfigurationFailsStartup(string key, string value, string expected)
    {
        var settings = new Dictionary<string, string?> { ["ReverseProxy:Enabled"] = "true" };
        settings[key] = value;
        using var factory = new DeploymentTestFactory(settings: settings);
        Assert.Contains(expected, Assert.Throws<InvalidOperationException>(() => factory.CreateApiClient()).Message);
    }

    [Fact]
    public void OptInDockerInternalTlsPermitsTrustServerCertificateWhileStillRejectingUnencrypted()
    {
        using var allowed = new DeploymentTestFactory(settings: new Dictionary<string, string?>
        {
            ["Deployment:AllowDockerInternalSqlServerTls"] = "true",
            ["ConnectionStrings:DefaultConnection"] = "Server=tcp:sqlserver,1433;Database=GameDistributionPlatform_Prod;User Id=sa;Password=Fixture!123;Encrypt=True;TrustServerCertificate=True;"
        });
        using var client = allowed.CreateApiClient();
        Assert.NotNull(client);

        using var unencrypted = new DeploymentTestFactory(settings: new Dictionary<string, string?>
        {
            ["Deployment:AllowDockerInternalSqlServerTls"] = "true",
            ["ConnectionStrings:DefaultConnection"] = "Server=tcp:sqlserver,1433;Database=GameDistributionPlatform_Prod;User Id=sa;Password=Fixture!123;Encrypt=False;TrustServerCertificate=True;"
        });
        Assert.Contains("ConnectionStrings:DefaultConnection",
            Assert.Throws<InvalidOperationException>(() => unencrypted.CreateApiClient()).Message);
    }

    [Fact]
    public async Task OptInProductionSeedingInitializesRolesCategoriesAndFirstAdminIdempotently()
    {
        var connectionString = $"Data Source=prod-seed-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False";
        await using var anchor = new SqliteConnection(connectionString);
        await anchor.OpenAsync();

        var settings = new Dictionary<string, string?>
        {
            ["Database:SeedRolesAndDefaultData"] = "true",
            ["Database:AllowProductionBootstrapAdmin"] = "true",
            ["BootstrapAdmin:Email"] = "vps-admin@example.test",
            ["BootstrapAdmin:Password"] = "StrongProd!123",
            ["BootstrapAdmin:DisplayName"] = "VPS Admin",
            ["Cors:AllowedOrigins:0"] = "https://gamevault.vercel.app"
        };

        for (var restart = 0; restart < 2; restart++)
        {
            using var factory = new DeploymentTestFactory("Production", settings, fixtureDatabase: connectionString);
            using var client = factory.CreateApiClient();
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(2, await db.Roles.CountAsync());
            Assert.Equal(SeedConstants.DefaultCategories.Count, await db.Categories.CountAsync());
            Assert.Single(await db.Users.ToListAsync());
        }
    }
}

internal sealed class DeploymentTestFactory(
    string environment = "Production",
    IReadOnlyDictionary<string, string?>? settings = null,
    string? fixtureDatabase = null,
    Action<IWebHostBuilder>? configure = null) : CustomWebApplicationFactory
{
    internal const string Host = "api.example.test";
    protected override string TestEnvironment => environment;
    protected override string SqliteConnectionString => fixtureDatabase ?? base.SqliteConnectionString;

    internal HttpClient CreateApiClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://" + Host),
        AllowAutoRedirect = false
    });

    protected override Dictionary<string, string?> GetTestSettings()
    {
        var values = base.GetTestSettings();
        values["AllowedHosts"] = Host;
        if (settings is not null)
            foreach (var setting in settings) values[setting.Key] = setting.Value;
        return values;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        configure?.Invoke(builder);
    }

    protected override void PrepareFixtureData(AppDbContext db)
    {
        // Để database trống, giúp phát hiện mọi thao tác seed từ startup trên Staging/Production.
    }
}
