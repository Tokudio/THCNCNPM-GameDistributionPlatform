using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Security;

public sealed class DeploymentHttpTests
{
    private const string Login = "/api/v1/auth/login";
    private const string SecretMarker = "TestOnly-Exception-Marker";
    private const string ProxyAddress = "192.0.2.10";
    private const string ClientAddress = "198.51.100.20";

    [Theory]
    [InlineData("ReverseProxy:KnownProxies:0", ProxyAddress)]
    [InlineData("ReverseProxy:KnownNetworks:0", "192.0.2.0/24")]
    public async Task TrustedForwardingUsesClientIpAndHttpsBeforeRateLimiting(string key, string value)
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?>
        {
            ["ReverseProxy:Enabled"] = "true",
            [key] = value,
            ["HttpSecurity:HstsEnabled"] = "true",
            ["HTTPS_PORT"] = "443"
        });

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var accepted = await SendLoginAsync(factory, ProxyAddress, "http", ClientAddress);
            Assert.Equal(StatusCodes.Status400BadRequest, accepted.Response.StatusCode);
            Assert.Equal(IPAddress.Parse(ClientAddress), accepted.Connection.RemoteIpAddress);
            Assert.Equal("https", accepted.Request.Scheme);
            Assert.Equal(DeploymentTestFactory.Host, accepted.Request.Host.Host);
            Assert.Equal("max-age=2592000", accepted.Response.Headers.StrictTransportSecurity);
        }
        var exhausted = await SendLoginAsync(factory, ProxyAddress, "http", $"203.0.113.23, {ClientAddress}", "http, https");
        Assert.Equal(StatusCodes.Status429TooManyRequests, exhausted.Response.StatusCode);
        Assert.Equal(IPAddress.Parse(ClientAddress), exhausted.Connection.RemoteIpAddress);
        Assert.Equal("no-store", exhausted.Response.Headers.CacheControl);
        Assert.True(int.TryParse(exhausted.Response.Headers.RetryAfter, out var seconds));
        Assert.InRange(seconds, 1, 60);

        // Có thể trùng hash bucket, nên dùng nhiều địa chỉ fixture để kiểm tra cách phân vùng.
        var responses = await Task.WhenAll(Enumerable.Range(21, 8)
            .Select(index => SendLoginAsync(factory, ProxyAddress, "http", $"198.51.100.{index}")));
        Assert.Contains(responses, context => context.Response.StatusCode == StatusCodes.Status400BadRequest);
        Assert.Equal(StatusCodes.Status429TooManyRequests,
            (await SendLoginAsync(factory, ProxyAddress, "http", ClientAddress)).Response.StatusCode);
    }

    [Theory]
    [InlineData(false, ProxyAddress)]
    [InlineData(true, "203.0.113.23")]
    [InlineData(true, "127.0.0.1")]
    [InlineData(true, null)]
    public async Task ForwardedHeadersFromUntrustedOrAbsentPeerDoNotChangeSchemeOrQuota(bool proxyEnabled, string? peer)
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?>
        {
            ["ReverseProxy:Enabled"] = proxyEnabled.ToString(),
            ["ReverseProxy:KnownProxies:0"] = ProxyAddress,
            ["HTTPS_PORT"] = "443"
        });
        var rejectedHttp = await SendLoginAsync(factory, peer, "http", ClientAddress);
        Assert.Equal(StatusCodes.Status307TemporaryRedirect, rejectedHttp.Response.StatusCode);
        Assert.Equal("https://" + DeploymentTestFactory.Host + Login, rejectedHttp.Response.Headers.Location);
        Assert.Equal("http", rejectedHttp.Request.Scheme);

        for (var attempt = 0; attempt < 6; attempt++)
        {
            var response = await SendLoginAsync(factory, peer, "https", $"198.51.100.{attempt + 21}");
            Assert.Equal(attempt == 5 ? StatusCodes.Status429TooManyRequests : StatusCodes.Status400BadRequest,
                response.Response.StatusCode);
            Assert.Equal(peer, response.Connection.RemoteIpAddress?.ToString());
        }
    }

    [Fact]
    public async Task ProductionWithoutRedirectDestinationRejectsPlainHttp()
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?> { ["HTTPS_PORT"] = "" });
        var response = await SendLoginAsync(factory, ProxyAddress, "http", ClientAddress);
        Assert.Equal(StatusCodes.Status400BadRequest, response.Response.StatusCode);
        Assert.Equal("application/problem+json", response.Response.ContentType);
        Assert.Equal("no-store", response.Response.Headers.CacheControl);
    }

    [Fact]
    public async Task ProductionAllowsLoopbackHttpHealthProbeForDockerHealthcheck()
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?> { ["HTTPS_PORT"] = "" });
        var loopbackHealth = await factory.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Loopback;
            context.Request.Scheme = "http";
            context.Request.Host = new HostString(DeploymentTestFactory.Host);
            context.Request.Method = "GET";
            context.Request.Path = "/health/live";
        });
        Assert.Equal(StatusCodes.Status200OK, loopbackHealth.Response.StatusCode);

        var remoteHealth = await factory.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(ClientAddress);
            context.Request.Scheme = "http";
            context.Request.Host = new HostString(DeploymentTestFactory.Host);
            context.Request.Method = "GET";
            context.Request.Path = "/health/live";
        });
        Assert.Equal(StatusCodes.Status400BadRequest, remoteHealth.Response.StatusCode);
    }

    [Fact]
    public async Task DockerCaddyPrivateNetworkProxyForwardsHttpsAndRealClientIpPerUser()
    {
        var tempKeysDir = Path.Combine(Path.GetTempPath(), $"gdp-dpkeys-{Guid.NewGuid():N}");
        try
        {
            using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?>
            {
                ["ReverseProxy:Enabled"] = "true",
                ["ReverseProxy:ForwardLimit"] = "1",
                ["ReverseProxy:KnownNetworks:0"] = "172.16.0.0/12",
                ["ReverseProxy:KnownNetworks:1"] = "10.0.0.0/8",
                ["ReverseProxy:KnownNetworks:2"] = "192.168.0.0/16",
                ["DataProtection:KeysDirectory"] = tempKeysDir
            });

            // Caddy container on Docker bridge 172.18.0.3 proxies client A and client B over HTTP to webapi:8080
            const string caddyIp = "172.18.0.3";
            const string clientA = "198.51.100.41";
            const string clientB = "198.51.100.42";

            for (var i = 0; i < 5; i++)
            {
                var ctxA = await SendLoginAsync(factory, caddyIp, "http", clientA, "https");
                Assert.Equal(StatusCodes.Status400BadRequest, ctxA.Response.StatusCode);
                Assert.Equal("https", ctxA.Request.Scheme);
                Assert.Equal(IPAddress.Parse(clientA), ctxA.Connection.RemoteIpAddress);
            }

            // Client A is rate-limited on attempt 6, while Client B behind the same Caddy IP still succeeds
            var blockedA = await SendLoginAsync(factory, caddyIp, "http", clientA, "https");
            Assert.Equal(StatusCodes.Status429TooManyRequests, blockedA.Response.StatusCode);

            var allowedB = await SendLoginAsync(factory, caddyIp, "http", clientB, "https");
            Assert.Equal(StatusCodes.Status400BadRequest, allowedB.Response.StatusCode);
            Assert.Equal(IPAddress.Parse(clientB), allowedB.Connection.RemoteIpAddress);
            Assert.True(Directory.Exists(tempKeysDir));
        }
        finally
        {
            if (Directory.Exists(tempKeysDir))
                Directory.Delete(tempKeysDir, recursive: true);
        }
    }

    [Fact]
    public async Task AllowedHostsUsesActualHostAndIgnoresForwardedHost()
    {
        using var factory = new DeploymentTestFactory(settings: new Dictionary<string, string?>
        {
            ["ReverseProxy:Enabled"] = "true",
            ["ReverseProxy:KnownProxies:0"] = ProxyAddress,
            ["AllowedHosts"] = $"{DeploymentTestFactory.Host}; alternate.example.test"
        });
        using var client = factory.CreateApiClient();
        using var allowed = await client.GetAsync("https://alternate.example.test/api/v1/games");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/games");
        request.Headers.Host = "unlisted.example.test";
        request.Headers.TryAddWithoutValidation("X-Forwarded-Host", DeploymentTestFactory.Host);
        using var denied = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
    }

    [Theory]
    [InlineData("Development", true, DeploymentTestFactory.Host, false)]
    [InlineData("Testing", true, DeploymentTestFactory.Host, false)]
    [InlineData("Staging", true, DeploymentTestFactory.Host, true)]
    [InlineData("Production", true, DeploymentTestFactory.Host, true)]
    [InlineData("Production", true, "localhost", false)]
    [InlineData("Production", false, DeploymentTestFactory.Host, false)]
    public async Task HstsIsOptInAndExcludesLocalEnvironmentsAndLoopback(string environment, bool enabled, string host, bool expected)
    {
        using var factory = new DeploymentTestFactory(environment, new Dictionary<string, string?>
        {
            ["AllowedHosts"] = host,
            ["HttpSecurity:HstsEnabled"] = enabled.ToString()
        });
        using var client = factory.CreateApiClient();
        using var response = await client.GetAsync($"https://{host}/api/v1/games");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        if (expected)
            Assert.Equal("max-age=2592000", response.Headers.GetValues("Strict-Transport-Security").Single());
        else
            Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData("/api/v1/games", HttpStatusCode.OK)]
    [InlineData("/api/v1/auth/me", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/orders/my", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/library/my", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/admin/games", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/unknown", HttpStatusCode.NotFound)]
    public async Task ApiResponsesAreNotCacheableAndHaveSecurityHeaders(string path, HttpStatusCode status)
    {
        using var factory = new DeploymentTestFactory();
        using var client = factory.CreateApiClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProductionReportsInfrastructureFailureOnceWithoutEchoingSecrets(bool jwtLookup)
    {
        using var logs = new CaptureLogs();
        using var factory = new DeploymentTestFactory(configure: builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services =>
            {
                if (jwtLookup)
                    services.AddScoped<IUserStore<ApplicationUser>, FailingUserStore>();
                else
                    services.AddScoped<IGameService>(_ => throw new InvalidOperationException(SecretMarker));
            });
        });
        using var client = factory.CreateApiClient();
        logs.Entries.Clear();
        var testToken = IntegrationTestHelper.CreateTestJwtToken(Guid.NewGuid());
        if (jwtLookup) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", testToken);
        var path = jwtLookup ? "/api/v1/auth/me" : "/api/v1/games";
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Empty(response.Headers.WwwAuthenticate);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(SecretMarker, body);
        Assert.DoesNotContain("stackTrace", body, StringComparison.OrdinalIgnoreCase);
        using var problem = JsonDocument.Parse(body);
        var traceId = problem.RootElement.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));
        var signal = Assert.Single(logs.Entries, entry => entry.Event.Name == "ApiRequestFailed");
        Assert.Contains(traceId, signal.Text);
        Assert.Contains(jwtLookup ? "JwtUserLookupException" : "InvalidOperationException", signal.Text);
        Assert.Null(signal.Exception);
        Assert.DoesNotContain(logs.Entries, entry => (entry.Text + entry.Exception).Contains(SecretMarker, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Entries, entry => (entry.Text + entry.Exception).Contains(testToken, StringComparison.Ordinal));
        Assert.Single(logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    private static async Task<HttpContext> SendLoginAsync(DeploymentTestFactory factory, string? address,
        string scheme, string forwardedFor, string forwardedProto = "https")
    {
        using var body = new MemoryStream("{}"u8.ToArray());
        return await factory.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
            context.Request.Scheme = scheme;
            context.Request.Host = new HostString(DeploymentTestFactory.Host);
            context.Request.Method = "POST";
            context.Request.Path = Login;
            context.Request.ContentType = "application/json";
            context.Request.Body = body;
            context.Request.Headers["X-Forwarded-For"] = forwardedFor;
            context.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
            context.Request.Headers["X-Forwarded-Host"] = "unlisted.example.test";
        });
    }

    private sealed class FailingUserStore(AppDbContext db) : UserStore<ApplicationUser, IdentityRole<Guid>, AppDbContext, Guid>(db)
    {
        public override Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(SecretMarker);
    }

    private sealed class CaptureLogs : ILoggerProvider
    {
        public ConcurrentQueue<(LogLevel Level, EventId Event, string Text, Exception? Exception)> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CaptureLogger(Entries);
        public void Dispose() { }

        private sealed class CaptureLogger(ConcurrentQueue<(LogLevel, EventId, string, Exception?)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => entries.Enqueue((logLevel, eventId, formatter(state, exception), exception));
        }
    }
}
