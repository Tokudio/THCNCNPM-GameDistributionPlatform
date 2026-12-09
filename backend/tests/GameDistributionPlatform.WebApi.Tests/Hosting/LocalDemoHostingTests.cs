using System.Net;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Hosting;

public sealed class LocalDemoHostingTests : IDisposable
{
    private const string Index = "<!doctype html><app-root></app-root>";
    private const string GameId = "25408626-4e57-4cdf-ae05-f3abd1d2f341";
    private readonly DirectoryInfo _package = Directory.CreateTempSubdirectory("gdp-local-release-");

    public LocalDemoHostingTests()
    {
        WriteFile("local-demo.release", "fixture");
        WriteFile("wwwroot/index.html", Index);
        WriteFile("wwwroot/main-AB12CD34.js", "export {};");
        WriteFile("wwwroot/assets/icon.svg", "<svg/>");
        WriteFile("wwwroot/api/v1/unknown-endpoint.json", "static fixture");
        WriteFile("wwwroot/unexpected.zip", "static fixture");
        WriteFile("DemoPackages/demo-signal-path.zip", "private fixture");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/store/games")]
    [InlineData("/checkout/" + GameId + "/payment")]
    [InlineData("/library/" + GameId)]
    [InlineData("/wishlist")]
    [InlineData("/admin/orders")]
    public async Task PublishedSpaRoutesServeIndexWithRevalidation(string path)
    {
        using var factory = new PackageFactory(_package.FullName);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Index, await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task OnlyHashedBundleGetsLongCache()
    {
        using var factory = new PackageFactory(_package.FullName);
        using var client = factory.CreateClient();
        using var bundle = await client.GetAsync("/main-AB12CD34.js");
        Assert.Equal(HttpStatusCode.OK, bundle.StatusCode);
        Assert.Equal("export {};", await bundle.Content.ReadAsStringAsync());
        Assert.True(bundle.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromDays(365), bundle.Headers.CacheControl?.MaxAge);
        Assert.Contains(bundle.Headers.CacheControl!.Extensions, item => item.Name == "immutable");
        Assert.Equal("nosniff", bundle.Headers.GetValues("X-Content-Type-Options").Single());
        using var icon = await client.GetAsync("/assets/icon.svg");
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.True(icon.Headers.CacheControl?.NoCache);
    }

    [Theory]
    [InlineData("/health/live", HttpStatusCode.OK, "Healthy")]
    [InlineData("/health/ready", HttpStatusCode.ServiceUnavailable, "Unhealthy")]
    public async Task VerifyHealthTakesPrecedenceOverStaticFilesAndSpa(string path, HttpStatusCode status, string expected)
    {
        WriteFile($"wwwroot{path}", Index);
        using var factory = new PackageFactory(_package.FullName);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/v1/unknown-endpoint")]
    [InlineData("/api/v1/unknown-endpoint.json")]
    [InlineData("/missing.js")]
    [InlineData("/store/missing.js")]
    [InlineData("/assets/not-found")]
    [InlineData("/DemoPackages/demo-signal-path.zip")]
    [InlineData("/unexpected.zip")]
    public async Task UnknownApiAndStaticFilesNeverReturnAngularHtml(string path)
    {
        using var factory = new PackageFactory(_package.FullName);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("app-root", await response.Content.ReadAsStringAsync());
        if (path.StartsWith("/api/", StringComparison.Ordinal))
            Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task VerificationModeKeepsApiChallengeAndSkipsDatabaseAndDemoFeatures()
    {
        using var factory = new PackageFactory(_package.FullName);
        using var client = factory.CreateClient();
        using var undefinedCatalog = await client.GetAsync("/api/v1/games");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, undefinedCatalog.StatusCode);
        Assert.Equal("application/problem+json", undefinedCatalog.Content.Headers.ContentType?.MediaType);
        Assert.True(undefinedCatalog.Headers.CacheControl?.NoStore);

        using var download = await client.GetAsync($"/api/v1/library/my/{GameId}/download");
        Assert.Equal(HttpStatusCode.Unauthorized, download.StatusCode);
        Assert.True(download.Headers.CacheControl?.NoStore);
        using var method = await client.PostAsync("/api/v1/games", null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, method.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(db.Roles);
        Assert.Empty(db.Categories);
        Assert.Empty(db.Users);
        Assert.False(scope.ServiceProvider.GetRequiredService<CheckoutAvailability>().MockPaymentAvailable);
        Assert.Null(scope.ServiceProvider.GetRequiredService<IGamePackageStorage>().Open(Guid.Parse(GameId)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Server=.;Database=GameDistributionPlatformDb;Integrated Security=True")]
    [InlineData("Server=.;Database=GameDistributionPlatform_Test;Integrated Security=True")]
    [InlineData("Server=remote.example.test;Database=GameDistributionPlatform_Demo;Integrated Security=True")]
    public void DemoRejectsMissingOrNonIsolatedConnectionBeforeStartup(string connection)
    {
        using var factory = new PackageFactory(_package.FullName, mode: "Demo", connection: connection);
        Assert.Contains("ConnectionStrings:LocalDemo", Assert.Throws<InvalidOperationException>(() => factory.CreateClient()).Message);
    }

    [Theory]
    [InlineData("Production", "Verify")]
    [InlineData("Development", "")]
    public void PackagedAppRequiresExplicitLocalDevelopmentMode(string environment, string mode)
    {
        using var factory = new PackageFactory(_package.FullName, environment, mode);
        Assert.Contains("Local Demo", Assert.Throws<InvalidOperationException>(() => factory.CreateClient()).Message);
    }

    public void Dispose() => _package.Delete(recursive: true);

    private void WriteFile(string name, string content)
    {
        var path = Path.Combine(_package.FullName, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private sealed class PackageFactory(string package, string environment = "Development", string mode = "Verify",
        string connection = "") : CustomWebApplicationFactory
    {
        protected override string TestEnvironment => environment;

        protected override Dictionary<string, string?> GetTestSettings()
        {
            var settings = base.GetTestSettings();
            settings["LocalDemo:Mode"] = mode;
            settings["LocalDemo:Port"] = "7443";
            settings["ConnectionStrings:LocalDemo"] = connection;
            settings[$"GameDownloads:Packages:{GameId}"] = "demo-signal-path.zip";
            return settings;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseContentRoot(package);
        }
    }
}
