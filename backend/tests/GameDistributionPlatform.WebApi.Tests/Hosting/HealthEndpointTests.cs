using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Hosting;

public sealed class HealthEndpointTests
{
    private const string Live = "/health/live";
    private const string Ready = "/health/ready";

    [Fact]
    public async Task LivenessSkipsDatabaseEvenWhenBearerAuthenticationWouldQueryIdentity()
    {
        using var database = new UnavailableConnection(_ => throw new ProbeDbException());
        using var fixture = new HealthFactory();
        using var factory = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(s => ReplaceDatabase(s, database)));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", IntegrationTestHelper.CreateTestJwtToken(Guid.NewGuid()));

        using var response = await client.GetAsync(Live);

        await AssertProbeAsync(response, HttpStatusCode.OK, "Healthy");
        Assert.Equal(0, database.OpenAttempts);
    }

    [Fact]
    public async Task ReadinessWorksWithReadOnlySqliteAndDoesNotSeed()
    {
        using var factory = new HealthFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await database.Database.ExecuteSqlRawAsync("PRAGMA query_only = ON;");

        for (var probe = 0; probe < 2; probe++)
        {
            using var response = await client.GetAsync(Ready);
            await AssertProbeAsync(response, HttpStatusCode.OK, "Healthy");
        }

        Assert.Empty(await database.Users.ToListAsync());
        Assert.Empty(await database.Roles.ToListAsync());
        Assert.Empty(await database.Categories.ToListAsync());
        Assert.Empty(await database.Orders.ToListAsync());
    }

    [Fact]
    public async Task DatabaseOutageDoesNotLeakConnectionStringOrProviderException()
    {
        using var database = new UnavailableConnection(_ => throw new ProbeDbException());
        using var logs = new ProbeLogs();
        using var fixture = new HealthFactory();
        using var factory = fixture.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(s => ReplaceDatabase(s, database));
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
        });
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Ready);
        await AssertProbeAsync(response, HttpStatusCode.ServiceUnavailable, "Unhealthy");
        using var live = await client.GetAsync(Live);
        await AssertProbeAsync(live, HttpStatusCode.OK, "Healthy");

        Assert.Equal(1, database.OpenAttempts);
        Assert.Contains(logs.Entries, entry => entry.Message.Contains("Database probe failed.", StringComparison.Ordinal));
        Assert.All(logs.Entries, entry =>
        {
            Assert.DoesNotContain(database.ConnectionString, entry.Message);
            Assert.DoesNotContain(ProbeDbException.Marker, entry.Message);
            Assert.False(entry.Exception is ProbeDbException);
        });
    }

    [Fact]
    public async Task SlowConnectionIsCancelledByReadinessDeadline()
    {
        var probeCancelled = false;
        using var database = new UnavailableConnection(async cancellation =>
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellation);
            }
            finally
            {
                probeCancelled = cancellation.IsCancellationRequested;
            }
        });
        using var fixture = new HealthFactory();
        using var factory = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(s => ReplaceDatabase(s, database)));
        using var client = factory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);

        using var response = await client.GetAsync(Ready);

        await AssertProbeAsync(response, HttpStatusCode.ServiceUnavailable, "Unhealthy");
        Assert.True(probeCancelled);
        Assert.Equal(1, database.OpenAttempts);
    }

    [Fact]
    public async Task BusinessRoutesStillRequireJwtAndReturnSecurityHeaders()
    {
        using var factory = new HealthFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/library/my");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
    }

    private static async Task AssertProbeAsync(HttpResponseMessage response, HttpStatusCode status, string body)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(body, await response.Content.ReadAsStringAsync());
    }

    private static void ReplaceDatabase(IServiceCollection services, DbConnection connection)
    {
        services.RemoveAll<AppDbContext>();
        services.RemoveAll<DbContextOptions>();
        services.RemoveAll<DbContextOptions<AppDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
    }

    private sealed class HealthFactory : CustomWebApplicationFactory
    {
        protected override string TestEnvironment => "Staging";
        protected override void PrepareFixtureData(AppDbContext db) { }
    }

    private sealed class ProbeDbException() : DbException(Marker)
    {
        public const string Marker = "Sensitive test-only provider details";
    }

    private sealed class UnavailableConnection(Func<CancellationToken, Task> open) : DbConnection
    {
        public int OpenAttempts { get; private set; }

        [AllowNull]
        public override string ConnectionString { get; set; } = "Data Source=probe-test-only-connection-marker";
        public override string Database => "ProbeFixture";
        public override string DataSource => "ProbeFixture";
        public override string ServerVersion => "0";
        public override ConnectionState State => ConnectionState.Closed;

        public override Task OpenAsync(CancellationToken cancellationToken)
        {
            OpenAttempts++;
            return open(cancellationToken);
        }

        public override void Open() => throw new NotSupportedException();
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
    }

    private sealed class ProbeLogs : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<(string Message, Exception? Exception)> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Enqueue((formatter(state, exception), exception));
        public void Dispose() { }
    }
}
