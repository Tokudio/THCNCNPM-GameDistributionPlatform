using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Refunds;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Checkout;

public sealed class GamePackageDownloadTests : IDisposable
{
    private readonly string _tempPackagesDir = Path.Combine(Path.GetTempPath(), "gvlt-pkg-tests-" + Guid.NewGuid().ToString("N"));
    private readonly CustomWebApplicationFactory _factory;

    public GamePackageDownloadTests()
    {
        Directory.CreateDirectory(_tempPackagesDir);
        _factory = new IsolatedPackageFactory(_tempPackagesDir);
    }

    [Fact]
    public async Task OwnedGameDownloadsFallbackZipAndBlocksUnownedOrRefundedUsers()
    {
        var (admin, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (owner, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User, "Minh Gamer");
        var (stranger, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);

        var paidGame = await CreatePublishedGameAsync(admin, "steam-style-rpg", 180_000m);

        // Unowned user rejected
        using var strangerDownload = await stranger.GetAsync($"/api/v1/library/{paidGame.Id}/download");
        Assert.Equal(HttpStatusCode.NotFound, strangerDownload.StatusCode);

        // Purchase via Mock Payment
        using var orderRes = await owner.PostAsJsonAsync("/api/v1/orders", new { gameId = paidGame.Id });
        Assert.Equal(HttpStatusCode.Created, orderRes.StatusCode);
        var order = await orderRes.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(order);

        using var payRes = await owner.PostAsJsonAsync($"/api/v1/orders/{order.Id}/mock-payment",
            new MockPaymentRequest { Outcome = MockPaymentOutcome.Success });
        Assert.Equal(HttpStatusCode.OK, payRes.StatusCode);

        // Owner downloads fallback zip cleanly
        using var downloadRes = await owner.GetAsync($"/api/v1/library/{paidGame.Id}/download");
        Assert.Equal(HttpStatusCode.OK, downloadRes.StatusCode);
        Assert.Equal("application/zip", downloadRes.Content.Headers.ContentType?.MediaType);
        Assert.Equal("steam-style-rpg-GameVault.zip", downloadRes.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        var bytes = await downloadRes.Content.ReadAsByteArrayAsync();
        using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
        {
            var readmeEntry = zip.GetEntry("README.txt");
            var manifestEntry = zip.GetEntry("game-manifest.json");
            Assert.NotNull(readmeEntry);
            Assert.NotNull(manifestEntry);

            using var readmeReader = new StreamReader(readmeEntry.Open(), Encoding.UTF8);
            var readmeText = await readmeReader.ReadToEndAsync();
            Assert.Contains("steam-style-rpg", readmeText);
            Assert.Contains("Minh Gamer", readmeText);
            Assert.Contains("UTC+07:00", readmeText);

            using var manifestReader = new StreamReader(manifestEntry.Open(), Encoding.UTF8);
            using var doc = JsonDocument.Parse(await manifestReader.ReadToEndAsync());
            Assert.Equal("GameVault", doc.RootElement.GetProperty("platform").GetString());
            Assert.Equal(paidGame.Id.ToString(), doc.RootElement.GetProperty("gameId").GetString());
            Assert.Equal("steam-style-rpg", doc.RootElement.GetProperty("slug").GetString());
        }

        // Refund order -> ownership revoked -> download must be denied
        using var refundReq = await owner.PostAsJsonAsync($"/api/v1/orders/{order.Id}/refund-requests",
            new CreateRefundRequestBody { Reason = "Không tương thích cấu hình máy tính." });
        Assert.Equal(HttpStatusCode.Created, refundReq.StatusCode);
        var refund = await refundReq.Content.ReadFromJsonAsync<RefundRequestDto>();
        Assert.NotNull(refund);

        using var approveRes = await admin.PostAsJsonAsync($"/api/v1/admin/refund-requests/{refund.Id}/approve",
            new ApproveRefundRequestBody { AdminNote = "Đã duyệt hoàn tiền." });
        Assert.Equal(HttpStatusCode.OK, approveRes.StatusCode);

        using var revokedDownload = await owner.GetAsync($"/api/v1/library/{paidGame.Id}/download");
        Assert.Equal(HttpStatusCode.NotFound, revokedDownload.StatusCode);
    }

    [Fact]
    public async Task AdminCanUploadAndDeleteCustomZipPackageWithStrictValidation()
    {
        var (admin, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (owner, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);

        var freeGame = await CreatePublishedGameAsync(admin, "custom-pkg-game", 0m);
        using var claim = await owner.PostAsJsonAsync("/api/v1/orders", new { gameId = freeGame.Id });
        Assert.Equal(HttpStatusCode.Created, claim.StatusCode);

        var validZipBytes = CreateValidZipBytes("custom-installer.txt", "GameVault Custom Binary Payload");

        // Regular user cannot manage packages
        using (var userUpload = CreateZipUpload("game.zip", validZipBytes))
        using (var forbidden = await owner.PostAsync($"/api/v1/admin/games/{freeGame.Id}/package", userUpload))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        // Reject spoofed magic bytes
        using (var spoofed = CreateZipUpload("fake.zip", Encoding.UTF8.GetBytes("NOT-A-ZIP-ARCHIVE")))
        using (var badMagic = await admin.PostAsync($"/api/v1/admin/games/{freeGame.Id}/package", spoofed))
        {
            Assert.Equal(HttpStatusCode.BadRequest, badMagic.StatusCode);
        }

        // Reject non-.zip extension
        using (var wrongExt = CreateZipUpload("installer.exe", validZipBytes))
        using (var badExt = await admin.PostAsync($"/api/v1/admin/games/{freeGame.Id}/package", wrongExt))
        {
            Assert.Equal(HttpStatusCode.BadRequest, badExt.StatusCode);
        }

        // Initial package status: default
        var beforeInfo = await admin.GetFromJsonAsync<AdminGamePackageInfo>($"/api/v1/admin/games/{freeGame.Id}/package");
        Assert.NotNull(beforeInfo);
        Assert.False(beforeInfo.HasCustomPackage);

        // Upload valid .zip package
        using (var upload = CreateZipUpload("build-v1.zip", validZipBytes))
        using (var okUpload = await admin.PostAsync($"/api/v1/admin/games/{freeGame.Id}/package", upload))
        {
            Assert.Equal(HttpStatusCode.OK, okUpload.StatusCode);
            var uploadedInfo = await okUpload.Content.ReadFromJsonAsync<AdminGamePackageInfo>();
            Assert.NotNull(uploadedInfo);
            Assert.True(uploadedInfo.HasCustomPackage);
            Assert.Equal("custom-pkg-game-GameVault.zip", uploadedInfo.FileName);
            Assert.Equal(validZipBytes.LongLength, uploadedInfo.SizeBytes);
        }

        // Stored outside wwwroot and not reachable via static URL
        var storedFile = Path.Combine(_tempPackagesDir, $"{freeGame.Id:D}.zip");
        Assert.True(File.Exists(storedFile));
        using var staticProbe = await owner.GetAsync($"/App_Data/game-packages/{freeGame.Id:D}.zip");
        Assert.Equal(HttpStatusCode.NotFound, staticProbe.StatusCode);

        // Owner downloads the custom uploaded ZIP
        using (var customDownload = await owner.GetAsync($"/api/v1/library/my/{freeGame.Id}/download"))
        {
            Assert.Equal(HttpStatusCode.OK, customDownload.StatusCode);
            Assert.Equal("custom-pkg-game-GameVault.zip", customDownload.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            using var zip = new ZipArchive(new MemoryStream(await customDownload.Content.ReadAsByteArrayAsync()));
            var customEntry = zip.GetEntry("custom-installer.txt");
            Assert.NotNull(customEntry);
            using var reader = new StreamReader(customEntry.Open());
            Assert.Equal("GameVault Custom Binary Payload", await reader.ReadToEndAsync());
        }

        // Delete custom package -> reverts cleanly to fallback ZIP
        using (var deleteRes = await admin.DeleteAsync($"/api/v1/admin/games/{freeGame.Id}/package"))
        {
            Assert.Equal(HttpStatusCode.OK, deleteRes.StatusCode);
            var deletedInfo = await deleteRes.Content.ReadFromJsonAsync<AdminGamePackageInfo>();
            Assert.NotNull(deletedInfo);
            Assert.False(deletedInfo.HasCustomPackage);
        }

        using (var fallbackDownload = await owner.GetAsync($"/api/v1/library/my/{freeGame.Id}/download"))
        {
            Assert.Equal(HttpStatusCode.OK, fallbackDownload.StatusCode);
            using var zip = new ZipArchive(new MemoryStream(await fallbackDownload.Content.ReadAsByteArrayAsync()));
            Assert.Null(zip.GetEntry("custom-installer.txt"));
            Assert.NotNull(zip.GetEntry("README.txt"));
            Assert.NotNull(zip.GetEntry("game-manifest.json"));
        }
    }

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_tempPackagesDir))
        {
            try { Directory.Delete(_tempPackagesDir, recursive: true); } catch { /* ignore */ }
        }
    }

    private static byte[] CreateValidZipBytes(string entryName, string content)
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName);
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write(content);
        }
        return ms.ToArray();
    }

    private static MultipartFormDataContent CreateZipUpload(string fileName, byte[] data)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        content.Add(file, "file", fileName);
        return content;
    }

    private async Task<GameResponse> CreatePublishedGameAsync(HttpClient admin, string slug, decimal price)
    {
        using var createRes = await admin.PostAsJsonAsync("/api/v1/admin/games", new SaveGameRequest
        {
            Title = slug,
            Slug = slug,
            Description = "Package test game",
            Price = price,
            Currency = "VND"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = (await createRes.Content.ReadFromJsonAsync<GameResponse>())!;
        using var pub = await admin.PatchAsJsonAsync($"/api/v1/admin/games/{created.Id}/status",
            new UpdateGameStatusRequest { Status = GameStatus.Published });
        Assert.Equal(HttpStatusCode.OK, pub.StatusCode);
        return (await pub.Content.ReadFromJsonAsync<GameResponse>())!;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAndSignInAsync(string role, string displayName = "Package Tester")
    {
        var client = _factory.CreateClient();
        const string password = "PackageFixture!123";
        var email = $"pkg-{Guid.NewGuid():N}@example.com";
        Guid userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, DisplayName = displayName, IsActive = true };
            Assert.True((await manager.CreateAsync(user, password)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, role)).Succeeded);
            userId = user.Id;
        }

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var credentials = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        return (client, userId);
    }

    private sealed class IsolatedPackageFactory(string packagesDirectory) : CustomWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["GameDownloads:PackagesDirectory"] = packagesDirectory
                }));
        }
    }
}

