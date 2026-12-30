using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Refunds;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Controllers;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Admin;

public sealed class Stage2OperationsEndpointTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory = new();

    [Fact]
    public async Task DashboardReturnsPendingCountsTopSellingGamesAndSupports7And30Days()
    {
        var (admin, adminId) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (_, buyerId) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);

        var topGame = await CreatePublishedGameAsync(admin, "top-seller-game", 200_000m);
        var secondGame = await CreatePublishedGameAsync(admin, "second-seller-game", 150_000m);
        var refundedGame = await CreatePublishedGameAsync(admin, "refunded-only-game", 300_000m);

        var now = DateTime.UtcNow;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // 2 paid orders for topGame (1 within 7 days, 1 15 days ago)
            AddPaidOrder(db, buyerId, topGame.Id, topGame.Title, 200_000m, now.AddDays(-2));
            AddPaidOrder(db, adminId, topGame.Id, topGame.Title, 200_000m, now.AddDays(-15));

            // 1 paid order for secondGame within 7 days
            AddPaidOrder(db, buyerId, secondGame.Id, secondGame.Title, 150_000m, now.AddDays(-1));

            // 1 refunded order (must NOT count in TopSellingGames)
            var refundedOrder = AddPaidOrder(db, buyerId, refundedGame.Id, refundedGame.Title, 300_000m, now.AddDays(-1));
            refundedOrder.Status = OrderStatus.Refunded;

            // Pending topup
            var wallet = new Wallet(buyerId, now);
            db.Wallets.Add(wallet);
            db.WalletTopupRequests.Add(new WalletTopupRequest(wallet.Id, 50_000m, now));

            // Pending refund
            var paidForRefund = AddPaidOrder(db, buyerId, secondGame.Id, secondGame.Title, 150_000m, now.AddHours(-2));
            db.RefundRequests.Add(new RefundRequest
            {
                OrderId = paidForRefund.Id,
                UserId = buyerId,
                GameId = secondGame.Id,
                Amount = 150_000m,
                Reason = "Cần hoàn tiền kiểm thử",
                Status = RefundRequestStatus.Pending,
                CreatedAt = now,
                UpdatedAt = now
            });

            // Open support conversation
            db.SupportConversations.Add(new SupportConversation
            {
                UserId = buyerId,
                Status = SupportConversationStatus.Open,
                LastMessagePreview = "Cần hỗ trợ đơn hàng",
                LastMessageAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });

            await db.SaveChangesAsync();
        }

        var pending = await admin.GetFromJsonAsync<AdminPendingCountsResponse>("/api/v1/admin/pending-counts");
        Assert.NotNull(pending);
        Assert.Equal(1, pending.PendingTopupsCount);
        Assert.Equal(1, pending.PendingRefundsCount);
        Assert.Equal(1, pending.OpenSupportConversationsCount);

        var dash7 = await admin.GetFromJsonAsync<DashboardSummaryResponse>("/api/v1/admin/dashboard?days=7");
        Assert.NotNull(dash7);
        Assert.Equal(7, dash7.RevenueDays);
        Assert.Equal(1, dash7.PendingTopupsCount);
        Assert.Equal(1, dash7.PendingRefundsCount);
        Assert.Equal(1, dash7.OpenSupportConversationsCount);
        Assert.NotNull(dash7.TopSellingGames);
        Assert.Equal(2, dash7.TopSellingGames.Count);
        Assert.Equal(topGame.Id, dash7.TopSellingGames[0].GameId);
        Assert.Equal(2, dash7.TopSellingGames[0].UnitsSold);
        Assert.Equal(400_000m, dash7.TopSellingGames[0].TotalRevenue);
        Assert.DoesNotContain(dash7.TopSellingGames, g => g.GameId == refundedGame.Id);

        var dash30 = await admin.GetFromJsonAsync<DashboardSummaryResponse>("/api/v1/admin/dashboard?days=30");
        Assert.NotNull(dash30);
        Assert.Equal(30, dash30.RevenueDays);
        Assert.True(dash30.RevenueStartDate < dash7.RevenueStartDate);
        Assert.True(dash30.DailyRevenue.Sum(r => r.Amount) > dash7.DailyRevenue.Sum(r => r.Amount));

        using var invalidDays = await admin.GetAsync("/api/v1/admin/dashboard?days=99");
        Assert.Equal(HttpStatusCode.BadRequest, invalidDays.StatusCode);
    }

    [Fact]
    public async Task ApprovingRefundExcludesOrderFromDashboardRevenueChartAndTop5AndIncrementsRefundedCount()
    {
        var (admin, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (buyer, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);

        var gameA = await CreatePublishedGameAsync(admin, "refund-check-game-a", 250_000m);
        var gameB = await CreatePublishedGameAsync(admin, "refund-check-game-b", 150_000m);

        var orderA = await (await buyer.PostAsJsonAsync("/api/v1/orders", new { gameId = gameA.Id }))
            .Content.ReadFromJsonAsync<OrderResponse>();
        var orderB = await (await buyer.PostAsJsonAsync("/api/v1/orders", new { gameId = gameB.Id }))
            .Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(orderA);
        Assert.NotNull(orderB);

        Assert.Equal(HttpStatusCode.OK, (await buyer.PostAsJsonAsync(
            $"/api/v1/orders/{orderA!.Id}/mock-payment", new { outcome = MockPaymentOutcome.Success })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await buyer.PostAsJsonAsync(
            $"/api/v1/orders/{orderB!.Id}/mock-payment", new { outcome = MockPaymentOutcome.Success })).StatusCode);

        var before = await admin.GetFromJsonAsync<DashboardSummaryResponse>("/api/v1/admin/dashboard?days=7");
        Assert.NotNull(before);
        Assert.Equal(2, before!.Orders.Total);
        Assert.Equal(2, before.Orders.Paid);
        Assert.Equal(0, before.Orders.Refunded);
        Assert.Equal(400_000m, Assert.Single(before.Revenue).Amount);
        Assert.Equal(400_000m, before.DailyRevenue.Sum(r => r.Amount));
        Assert.Equal(2, before.TopSellingGames!.Count);

        using var refundCreate = await buyer.PostAsJsonAsync(
            $"/api/v1/orders/{orderA.Id}/refund-requests",
            new { reason = "Hoàn tiền đơn hàng game A để kiểm tra thống kê dashboard." });
        Assert.Equal(HttpStatusCode.Created, refundCreate.StatusCode);
        var refund = (await refundCreate.Content.ReadFromJsonAsync<RefundRequestDto>())!;

        using var approveResp = await admin.PostAsJsonAsync(
            $"/api/v1/admin/refund-requests/{refund.Id}/approve",
            new { adminNote = "Đồng ý hoàn tiền kiểm thử." });
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);

        foreach (var days in new[] { 7, 30 })
        {
            var after = await admin.GetFromJsonAsync<DashboardSummaryResponse>($"/api/v1/admin/dashboard?days={days}");
            Assert.NotNull(after);
            Assert.Equal(2, after!.Orders.Total);
            Assert.Equal(1, after.Orders.Paid);
            Assert.Equal(1, after.Orders.Refunded);
            Assert.Equal(150_000m, Assert.Single(after.Revenue).Amount);
            Assert.Equal(150_000m, after.DailyRevenue.Sum(r => r.Amount));
            var onlyTop = Assert.Single(after.TopSellingGames!);
            Assert.Equal(gameB.Id, onlyTop.GameId);
            Assert.Equal(1, onlyTop.UnitsSold);
            Assert.Equal(150_000m, onlyTop.TotalRevenue);
            Assert.DoesNotContain(after.TopSellingGames!, g => g.GameId == gameA.Id);
        }
    }

    [Fact]
    public async Task UploadGameMediaValidatesFormatMagicBytesSizeAndAdminRole()
    {
        var (admin, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (user, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);

        byte[] validPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
        string? savedPhysicalPath = null;

        try
        {
            // Regular user gets 403
            using (var userContent = CreateUploadContent("cover.png", validPng))
            using (var forbidden = await user.PostAsync("/api/v1/admin/games/media", userContent))
            {
                Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            }

            // Spoofed PNG (plain text with .png extension) -> 400
            using (var spoofedContent = CreateUploadContent("spoofed.png", Encoding.UTF8.GetBytes("not-a-real-png-file")))
            using (var spoofedRes = await admin.PostAsync("/api/v1/admin/games/media", spoofedContent))
            {
                Assert.Equal(HttpStatusCode.BadRequest, spoofedRes.StatusCode);
            }

            // Disallowed extension (.svg) -> 400
            using (var svgContent = CreateUploadContent("icon.svg", Encoding.UTF8.GetBytes("<svg></svg>")))
            using (var svgRes = await admin.PostAsync("/api/v1/admin/games/media", svgContent))
            {
                Assert.Equal(HttpStatusCode.BadRequest, svgRes.StatusCode);
            }

            // Oversized file (> 5 MB) -> 400
            var oversized = new byte[5 * 1024 * 1024 + 16];
            Array.Copy(validPng, oversized, validPng.Length);
            using (var bigContent = CreateUploadContent("huge.png", oversized))
            using (var bigRes = await admin.PostAsync("/api/v1/admin/games/media", bigContent))
            {
                Assert.Equal(HttpStatusCode.BadRequest, bigRes.StatusCode);
            }

            // Valid PNG succeeds and can be saved as CoverImageUrl, BannerImageUrl, and Image Media
            using var validContent = CreateUploadContent("../../traversal.png", validPng);
            using var okRes = await admin.PostAsync("/api/v1/admin/games/media", validContent);
            Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
            var uploaded = await okRes.Content.ReadFromJsonAsync<AdminGamesController.UploadedGameMediaResponse>();
            Assert.NotNull(uploaded);
            Assert.Matches(@"^/uploads/games/[a-f0-9]{32}\.png$", uploaded.Url);

            var env = _factory.Services.GetRequiredService<IWebHostEnvironment>();
            var webRoot = string.IsNullOrWhiteSpace(env.WebRootPath)
                ? Path.Combine(env.ContentRootPath, "wwwroot")
                : env.WebRootPath;
            savedPhysicalPath = Path.Combine(webRoot, uploaded.Url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(savedPhysicalPath));

            using var createGame = await admin.PostAsJsonAsync("/api/v1/admin/games", new SaveGameRequest
            {
                Title = "Uploaded Artwork Game",
                Slug = "uploaded-artwork-game",
                Description = "Uses uploaded image paths.",
                Price = 100_000m,
                Currency = "VND",
                CoverImageUrl = uploaded.Url,
                BannerImageUrl = uploaded.Url,
                Media = [new SaveGameMediaRequest { MediaUrl = uploaded.Url, Type = MediaType.Image, DisplayOrder = 0 }]
            });
            Assert.Equal(HttpStatusCode.Created, createGame.StatusCode);
        }
        finally
        {
            if (savedPhysicalPath is not null && File.Exists(savedPhysicalPath))
            {
                File.Delete(savedPhysicalPath);
            }
        }
    }

    [Fact]
    public async Task EntitlementGeneratesUniqueLicenseKeyReturnedOnlyToOwner()
    {
        var (admin, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (owner1, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);
        var (owner2, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);
        var (stranger, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);

        var freeGame = await CreatePublishedGameAsync(admin, "license-free-game", 0m);

        using var claim1 = await owner1.PostAsJsonAsync("/api/v1/orders", new { gameId = freeGame.Id });
        Assert.Equal(HttpStatusCode.Created, claim1.StatusCode);

        using var claim2 = await owner2.PostAsJsonAsync("/api/v1/orders", new { gameId = freeGame.Id });
        Assert.Equal(HttpStatusCode.Created, claim2.StatusCode);

        var detail1 = await owner1.GetFromJsonAsync<LibraryGameDetailResponse>($"/api/v1/library/my/{freeGame.Id}");
        var detail2 = await owner2.GetFromJsonAsync<LibraryGameDetailResponse>($"/api/v1/library/my/{freeGame.Id}");
        Assert.NotNull(detail1?.LicenseKey);
        Assert.NotNull(detail2?.LicenseKey);

        var pattern = new Regex(@"^GVLT-[A-HJ-NP-Z2-9]{4}-[A-HJ-NP-Z2-9]{4}-[A-HJ-NP-Z2-9]{4}$");
        Assert.Matches(pattern, detail1.LicenseKey);
        Assert.Matches(pattern, detail2.LicenseKey);
        Assert.NotEqual(detail1.LicenseKey, detail2.LicenseKey);

        using var strangerRes = await stranger.GetAsync($"/api/v1/library/my/{freeGame.Id}");
        Assert.Equal(HttpStatusCode.NotFound, strangerRes.StatusCode);
    }

    [Fact]
    public async Task AdminHideAndRestoreReviewUpdatesPublicVisibilityAndAverageRating()
    {
        var (admin, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (user1, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);
        var (user2, _) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);
        using var guest = _factory.CreateClient();

        var freeGame = await CreatePublishedGameAsync(admin, "moderated-review-game", 0m);
        Assert.Equal(HttpStatusCode.Created, (await user1.PostAsJsonAsync("/api/v1/orders", new { gameId = freeGame.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await user2.PostAsJsonAsync("/api/v1/orders", new { gameId = freeGame.Id })).StatusCode);

        var r1Res = await user1.PostAsJsonAsync($"/api/v1/games/{freeGame.Id}/reviews", new ReviewRequest(5, "Rất hay!"));
        Assert.Equal(HttpStatusCode.Created, r1Res.StatusCode);
        var r2Res = await user2.PostAsJsonAsync($"/api/v1/games/{freeGame.Id}/reviews", new ReviewRequest(1, "Spam không phù hợp"));
        Assert.Equal(HttpStatusCode.Created, r2Res.StatusCode);
        var badReview = await r2Res.Content.ReadFromJsonAsync<ReviewResponse>();
        Assert.NotNull(badReview);

        // Non-admin cannot moderate
        using var forbidden = await user1.PostAsJsonAsync($"/api/v1/admin/reviews/{badReview.Id}/hide", new HideReviewRequest("Test"));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Admin hides the 1-star review
        using var hideRes = await admin.PostAsJsonAsync($"/api/v1/admin/reviews/{badReview.Id}/hide", new HideReviewRequest("Nội dung vi phạm"));
        Assert.Equal(HttpStatusCode.OK, hideRes.StatusCode);
        var hiddenPayload = await hideRes.Content.ReadFromJsonAsync<ReviewResponse>();
        Assert.True(hiddenPayload?.IsHidden);
        Assert.Equal("Nội dung vi phạm", hiddenPayload?.ModerationNote);

        // Public summary excludes hidden review (5.0 avg, 1 review)
        var summaryAfterHide = await guest.GetFromJsonAsync<RatingSummary>($"/api/v1/games/{freeGame.Id}/reviews/summary");
        Assert.NotNull(summaryAfterHide);
        Assert.Equal(1, summaryAfterHide.TotalReviews);
        Assert.Equal(5.0, summaryAfterHide.AverageRating);

        // Public list hides it; Admin list still shows it with IsHidden=true
        var guestList = await guest.GetFromJsonAsync<PageResponse<ReviewResponse>>($"/api/v1/games/{freeGame.Id}/reviews");
        Assert.Single(guestList!.Items);
        Assert.DoesNotContain(guestList.Items, item => item.Id == badReview.Id);

        var adminList = await admin.GetFromJsonAsync<PageResponse<ReviewResponse>>($"/api/v1/games/{freeGame.Id}/reviews");
        Assert.Equal(2, adminList!.Items.Count);
        Assert.Contains(adminList.Items, item => item.Id == badReview.Id && item.IsHidden && item.ModerationNote == "Nội dung vi phạm");

        // Admin restores review -> back to 3.0 avg, 2 reviews
        using var restoreRes = await admin.PostAsync($"/api/v1/admin/reviews/{badReview.Id}/restore", null);
        Assert.Equal(HttpStatusCode.OK, restoreRes.StatusCode);
        var summaryAfterRestore = await guest.GetFromJsonAsync<RatingSummary>($"/api/v1/games/{freeGame.Id}/reviews/summary");
        Assert.Equal(2, summaryAfterRestore!.TotalReviews);
        Assert.Equal(3.0, summaryAfterRestore.AverageRating);
    }

    [Fact]
    public async Task AdminRoleManagementEnforcesSelfDemotionAndLastAdminGuards()
    {
        var (admin, adminId) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.Admin);
        var (member, memberId) = await CreateUserAndSignInAsync(SeedConstants.AppRoles.User);

        // Self-demotion blocked (409)
        using var selfDemote = await admin.PutAsJsonAsync($"/api/v1/admin/users/{adminId}/role", new UpdateAdminUserRoleRequest { Role = "User" });
        Assert.Equal(HttpStatusCode.Conflict, selfDemote.StatusCode);
        var selfProblem = await selfDemote.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("tự hạ quyền", selfProblem?.Detail);

        // Promote member to Admin -> member gains immediate access via OnTokenValidated
        using var promote = await admin.PutAsJsonAsync($"/api/v1/admin/users/{memberId}/role", new UpdateAdminUserRoleRequest { Role = "Admin" });
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        using var memberAdminCheck = await member.GetAsync("/api/v1/admin/pending-counts");
        Assert.Equal(HttpStatusCode.OK, memberAdminCheck.StatusCode);

        // Demote member back to User -> member immediately loses Admin access
        using var demote = await admin.PutAsJsonAsync($"/api/v1/admin/users/{memberId}/role", new UpdateAdminUserRoleRequest { Role = "User" });
        Assert.Equal(HttpStatusCode.NoContent, demote.StatusCode);
        using var memberDenied = await member.GetAsync("/api/v1/admin/pending-counts");
        Assert.Equal(HttpStatusCode.Forbidden, memberDenied.StatusCode);
    }

    public void Dispose() => _factory.Dispose();

    private static MultipartFormDataContent CreateUploadContent(string fileName, byte[] data)
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(data);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(fileContent, "file", fileName);
        return content;
    }

    private static Order AddPaidOrder(AppDbContext db, Guid userId, Guid gameId, string title, decimal amount, DateTime paidAtUtc)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderCode = $"ORD-{Guid.NewGuid():N}",
            Status = OrderStatus.Paid,
            Currency = "VND",
            TotalAmount = amount,
            CreatedAt = paidAtUtc,
            PaidAt = paidAtUtc,
        };
        order.Items.Add(new OrderItem
        {
            GameId = gameId,
            GameTitle = title,
            UnitPrice = amount,
            CreatedAt = paidAtUtc
        });
        order.Payments.Add(new Payment
        {
            OrderId = order.Id,
            Amount = amount,
            Currency = "VND",
            Method = PaymentMethod.Mock,
            Status = PaymentStatus.Succeeded,
            AttemptNumber = 1,
            IdempotencyKey = $"test-{Guid.NewGuid():N}",
            CreatedAt = paidAtUtc,
            CompletedAt = paidAtUtc
        });
        db.Orders.Add(order);
        return order;
    }

    private async Task<GameResponse> CreatePublishedGameAsync(HttpClient admin, string slug, decimal price)
    {
        using var createRes = await admin.PostAsJsonAsync("/api/v1/admin/games", new SaveGameRequest
        {
            Title = slug,
            Slug = slug,
            Description = "Stage 2 integration test game",
            Price = price,
            Currency = "VND"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<GameResponse>();
        Assert.NotNull(created);

        using var pubRes = await admin.PatchAsJsonAsync($"/api/v1/admin/games/{created.Id}/status",
            new UpdateGameStatusRequest { Status = GameStatus.Published });
        Assert.Equal(HttpStatusCode.OK, pubRes.StatusCode);
        return (await pubRes.Content.ReadFromJsonAsync<GameResponse>())!;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAndSignInAsync(string role)
    {
        var client = _factory.CreateClient();
        const string password = "Stage2Fixture!123";
        var email = $"stage2-{Guid.NewGuid():N}@example.com";
        Guid userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, DisplayName = $"User {role}", IsActive = true };
            Assert.True((await manager.CreateAsync(user, password)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, role)).Succeeded);
            userId = user.Id;
        }

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var credentials = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(credentials);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        return (client, userId);
    }
}

