using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Refunds;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Refunds;

public sealed class RefundRequestTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Create_Within48Hours_ReturnsCreatedAndUpdatesOrderHistoryMetadata()
    {
        var userId = await SeedUserAsync("buyer1@example.test", "User");
        var game = await SeedGameAsync("Star Runner", 250_000m);
        var paidAt = DateTime.UtcNow.AddHours(-47).AddMinutes(-50);
        var order = await SeedOrderAsync(userId, game, OrderStatus.Paid, 250_000m, paidAt, grantLibrary: true);

        using var client = CreateClient(userId, "User");

        // Before requesting: order history marks order eligible for refund.
        var beforePage = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>("/api/v1/orders/my");
        var beforeOrder = Assert.Single(beforePage!.Items);
        Assert.True(beforeOrder.CanRequestRefund);
        Assert.Null(beforeOrder.RefundStatus);
        Assert.Null(beforeOrder.RefundIneligibleReason);

        using var createResponse = await client.PostAsJsonAsync(
            $"/api/v1/orders/{order.Id}/refund-requests",
            new { reason = "Trò chơi gặp lỗi giật khung hình trên máy của tôi." });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<RefundRequestDto>();
        Assert.NotNull(created);
        Assert.Equal(order.Id, created!.OrderId);
        Assert.Equal(250_000m, created.Amount);
        Assert.Equal(RefundRequestStatus.Pending, created.Status);

        // After requesting: order history reflects Pending status and disables duplicate button.
        var afterPage = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>("/api/v1/orders/my");
        var afterOrder = Assert.Single(afterPage!.Items);
        Assert.False(afterOrder.CanRequestRefund);
        Assert.Equal("Pending", afterOrder.RefundStatus);

        // User's own refund list contains the request.
        var myRefunds = await client.GetFromJsonAsync<PageResponse<RefundRequestDto>>("/api/v1/refund-requests/my");
        Assert.Equal(created.Id, Assert.Single(myRefunds!.Items).Id);
    }

    [Fact]
    public async Task Create_Past48Hours_ReturnsBadRequestWithTwoDayMessage_AndMarksOrderExpired()
    {
        var userId = await SeedUserAsync("buyer-late@example.test", "User");
        var game = await SeedGameAsync("Late Tactics", 180_000m);
        var paidAt = DateTime.UtcNow.AddHours(-48).AddMinutes(-5);
        var order = await SeedOrderAsync(userId, game, OrderStatus.Paid, 180_000m, paidAt, grantLibrary: true);

        using var client = CreateClient(userId, "User");

        var ordersPage = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>("/api/v1/orders/my");
        var summary = Assert.Single(ordersPage!.Items);
        Assert.False(summary.CanRequestRefund);
        Assert.Equal("Quá hạn hoàn tiền (2 ngày)", summary.RefundIneligibleReason);

        using var response = await client.PostAsJsonAsync(
            $"/api/v1/orders/{order.Id}/refund-requests",
            new { reason = "Tôi muốn hoàn tiền vì không còn thời gian chơi nữa." });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("2 ngày", body);
    }

    [Fact]
    public async Task Create_RejectsFreeGame_PendingOrder_DuplicatePending_AndIdor()
    {
        var ownerId = await SeedUserAsync("owner@example.test", "User");
        var otherUserId = await SeedUserAsync("other@example.test", "User");
        var freeGame = await SeedGameAsync("Free Arena", 0m);
        var paidGame = await SeedGameAsync("Paid Quest", 320_000m);
        var now = DateTime.UtcNow.AddHours(-2);

        var freeOrder = await SeedOrderAsync(ownerId, freeGame, OrderStatus.Paid, 0m, now, grantLibrary: true);
        var pendingOrder = await SeedOrderAsync(ownerId, paidGame, OrderStatus.Pending, 320_000m, null, grantLibrary: false);
        var validOrder = await SeedOrderAsync(ownerId, paidGame, OrderStatus.Paid, 320_000m, now, grantLibrary: true);

        using var ownerClient = CreateClient(ownerId, "User");
        using var otherClient = CreateClient(otherUserId, "User");

        // Free game -> 400
        using var freeResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/orders/{freeOrder.Id}/refund-requests",
            new { reason = "Thử hoàn tiền trò chơi miễn phí không hợp lệ." });
        Assert.Equal(HttpStatusCode.BadRequest, freeResp.StatusCode);

        // Pending order -> 400
        using var pendingResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/orders/{pendingOrder.Id}/refund-requests",
            new { reason = "Thử hoàn tiền đơn hàng chưa thanh toán." });
        Assert.Equal(HttpStatusCode.BadRequest, pendingResp.StatusCode);

        // IDOR (other user) -> 404
        using var idorResp = await otherClient.PostAsJsonAsync(
            $"/api/v1/orders/{validOrder.Id}/refund-requests",
            new { reason = "Người dùng khác cố gắng hoàn tiền đơn này." });
        Assert.Equal(HttpStatusCode.NotFound, idorResp.StatusCode);

        // First valid request -> 201
        using var firstResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/orders/{validOrder.Id}/refund-requests",
            new { reason = "Mua nhầm phiên bản trò chơi trên cửa hàng." });
        Assert.Equal(HttpStatusCode.Created, firstResp.StatusCode);

        // Duplicate while Pending -> 409
        using var duplicateResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/orders/{validOrder.Id}/refund-requests",
            new { reason = "Gửi lại yêu cầu hoàn tiền lần thứ hai." });
        Assert.Equal(HttpStatusCode.Conflict, duplicateResp.StatusCode);
    }

    [Fact]
    public async Task AdminApprove_AutoCreatesWallet_CreditsExactAmount_RemovesLibrary_SetsRefunded_AndIsIdempotent()
    {
        var userId = await SeedUserAsync("refundee@example.test", "User");
        var adminId = await SeedUserAsync("admin-refund@example.test", "Admin");
        var game = await SeedGameAsync("Void Odyssey", 450_000m);
        var order = await SeedOrderAsync(userId, game, OrderStatus.Paid, 450_000m, DateTime.UtcNow.AddHours(-5), grantLibrary: true);

        using var userClient = CreateClient(userId, "User");
        using var adminClient = CreateClient(adminId, "Admin");

        using var createResp = await userClient.PostAsJsonAsync(
            $"/api/v1/orders/{order.Id}/refund-requests",
            new { reason = "Trò chơi không khởi chạy được trên cấu hình của tôi." });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<RefundRequestDto>())!;

        // Approve first time.
        using var approve1 = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/refund-requests/{created.Id}/approve",
            new { adminNote = "Đã kiểm tra điều kiện 48h và duyệt hoàn tiền." });
        Assert.Equal(HttpStatusCode.OK, approve1.StatusCode);
        var approved1 = (await approve1.Content.ReadFromJsonAsync<RefundRequestDto>())!;
        Assert.Equal(RefundRequestStatus.Approved, approved1.Status);
        Assert.Equal(adminId, approved1.ReviewedByAdminId);
        Assert.NotNull(approved1.ReviewedAt);

        // Approve second time (idempotency check — MUST NOT double-credit!).
        using var approve2 = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/refund-requests/{created.Id}/approve",
            new { adminNote = "Bấm duyệt lại lần 2." });
        Assert.Equal(HttpStatusCode.OK, approve2.StatusCode);
        var approved2 = (await approve2.Content.ReadFromJsonAsync<RefundRequestDto>())!;
        Assert.Equal(RefundRequestStatus.Approved, approved2.Status);

        // Verify final database state cleanly.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var wallet = await db.Wallets.AsNoTracking().SingleOrDefaultAsync(w => w.UserId == userId);
        Assert.NotNull(wallet);
        Assert.Equal(450_000m, wallet!.Balance);
        Assert.Equal(1L, wallet.LastSequence);

        var txs = await db.WalletTransactions.AsNoTracking().Where(t => t.WalletId == wallet.Id).ToListAsync();
        var tx = Assert.Single(txs);
        Assert.Equal(WalletTransactionType.RefundCredit, tx.Type);
        Assert.Equal(450_000m, tx.Amount);
        Assert.Equal(0m, tx.BalanceBefore);
        Assert.Equal(450_000m, tx.BalanceAfter);
        Assert.Equal(created.Id, tx.RefundRequestId);

        var stillOwned = await db.UserLibraries.AsNoTracking().AnyAsync(l => l.UserId == userId && l.GameId == game.Id);
        Assert.False(stillOwned);

        var refreshedOrder = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Refunded, refreshedOrder.Status);

        var notifications = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.Type == NotificationType.RefundApproved)
            .ToListAsync();
        Assert.Single(notifications);
    }

    [Fact]
    public async Task AdminReject_RequiresNote_PreservesOwnershipAndWallet_AndCreatesRejectionNotification()
    {
        var userId = await SeedUserAsync("rejectee@example.test", "User");
        var adminId = await SeedUserAsync("admin-reject@example.test", "Admin");
        var game = await SeedGameAsync("Dungeon Core", 199_000m);
        var order = await SeedOrderAsync(userId, game, OrderStatus.Paid, 199_000m, DateTime.UtcNow.AddHours(-3), grantLibrary: true);

        using var userClient = CreateClient(userId, "User");
        using var adminClient = CreateClient(adminId, "Admin");

        var created = (await (await userClient.PostAsJsonAsync(
            $"/api/v1/orders/{order.Id}/refund-requests",
            new { reason = "Tôi đổi ý sau khi mua trò chơi này." }))
            .Content.ReadFromJsonAsync<RefundRequestDto>())!;

        // Empty note -> 400
        using var badReject = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/refund-requests/{created.Id}/reject",
            new { adminNote = "" });
        Assert.Equal(HttpStatusCode.BadRequest, badReject.StatusCode);

        // Valid reject -> 200
        using var rejectResp = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/refund-requests/{created.Id}/reject",
            new { adminNote = "Tài khoản đã vượt quá giới hạn hoàn tiền thử nghiệm." });
        Assert.Equal(HttpStatusCode.OK, rejectResp.StatusCode);
        var rejected = (await rejectResp.Content.ReadFromJsonAsync<RefundRequestDto>())!;
        Assert.Equal(RefundRequestStatus.Rejected, rejected.Status);
        Assert.Equal("Tài khoản đã vượt quá giới hạn hoàn tiền thử nghiệm.", rejected.AdminNote);

        // Verify library preserved, order still Paid, no wallet created, notification created.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.True(await db.UserLibraries.AsNoTracking().AnyAsync(l => l.UserId == userId && l.GameId == game.Id));
        Assert.Equal(OrderStatus.Paid, (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id)).Status);
        Assert.False(await db.Wallets.AsNoTracking().AnyAsync(w => w.UserId == userId));
        Assert.Single(await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.Type == NotificationType.RefundRejected)
            .ToListAsync());
    }

    [Fact]
    public async Task AdminEndpoints_ForbidNonAdmin_AndSupportFilterAndSearch()
    {
        var userId = await SeedUserAsync("player-search@example.test", "User");
        var adminId = await SeedUserAsync("admin-search@example.test", "Admin");
        var gameA = await SeedGameAsync("Alpha Blade", 120_000m);
        var gameB = await SeedGameAsync("Beta Craft", 220_000m);
        var orderA = await SeedOrderAsync(userId, gameA, OrderStatus.Paid, 120_000m, DateTime.UtcNow.AddHours(-1), grantLibrary: true);
        var orderB = await SeedOrderAsync(userId, gameB, OrderStatus.Paid, 220_000m, DateTime.UtcNow.AddHours(-1), grantLibrary: true);

        using var userClient = CreateClient(userId, "User");
        using var adminClient = CreateClient(adminId, "Admin");

        // Regular user forbidden on admin endpoint.
        using var forbidden = await userClient.GetAsync("/api/v1/admin/refund-requests");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var reqA = (await (await userClient.PostAsJsonAsync(
            $"/api/v1/orders/{orderA.Id}/refund-requests",
            new { reason = "Yêu cầu hoàn tiền trò chơi Alpha Blade." })).Content.ReadFromJsonAsync<RefundRequestDto>())!;
        _ = (await (await userClient.PostAsJsonAsync(
            $"/api/v1/orders/{orderB.Id}/refund-requests",
            new { reason = "Yêu cầu hoàn tiền trò chơi Beta Craft." })).Content.ReadFromJsonAsync<RefundRequestDto>())!;

        await adminClient.PostAsJsonAsync($"/api/v1/admin/refund-requests/{reqA.Id}/approve", new { });

        var onlyPending = await adminClient.GetFromJsonAsync<PageResponse<RefundRequestDto>>(
            $"/api/v1/admin/refund-requests?status={(int)RefundRequestStatus.Pending}");
        Assert.Equal("Beta Craft", Assert.Single(onlyPending!.Items).GameTitle);

        var searched = await adminClient.GetFromJsonAsync<PageResponse<RefundRequestDto>>(
            "/api/v1/admin/refund-requests?search=Alpha");
        Assert.Equal(reqA.Id, Assert.Single(searched!.Items).Id);
    }

    private HttpClient CreateClient(Guid userId, string role)
    {
        var client = _factory.CreateClient();
        var token = IntegrationTestHelper.CreateTestJwtToken(
            userId: userId,
            email: $"{role.ToLowerInvariant()}-{userId:N}@example.test",
            role: role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Guid> SeedUserAsync(string email, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = $"User {email.Split('@')[0]}",
            EmailConfirmed = true,
            IsActive = true,
        };
        var create = await users.CreateAsync(user, "TestPass!123");
        Assert.True(create.Succeeded, string.Join(", ", create.Errors.Select(e => e.Description)));
        var addRole = await users.AddToRoleAsync(user, role);
        Assert.True(addRole.Succeeded);
        return user.Id;
    }

    private async Task<Game> SeedGameAsync(string title, decimal price)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var game = new Game
        {
            Id = Guid.NewGuid(),
            Title = title,
            Slug = $"{title.ToLowerInvariant().Replace(' ', '-')}-{Guid.NewGuid():N}",
            Description = "Full description",
            Price = price,
            DiscountPercent = 0,
            Currency = "VND",
            Status = GameStatus.Published,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return game;
    }

    private async Task<Order> SeedOrderAsync(
        Guid userId,
        Game game,
        OrderStatus status,
        decimal totalAmount,
        DateTime? paidAt,
        bool grantLibrary)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var createdAt = paidAt ?? DateTime.UtcNow.AddHours(-1);
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = status,
            Currency = "VND",
            TotalAmount = totalAmount,
            CreatedAt = createdAt,
            PaidAt = paidAt,
            UpdatedAt = createdAt,
        };
        order.OrderCode = $"ORD-{order.Id:N}";
        var item = new OrderItem
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            GameId = game.Id,
            GameTitle = game.Title,
            UnitPrice = totalAmount,
            CreatedAt = createdAt,
        };
        order.Items.Add(item);
        db.Orders.Add(order);

        if (grantLibrary)
        {
            db.UserLibraries.Add(new UserLibrary
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                GameId = game.Id,
                OrderItemId = item.Id,
                AcquiredAt = createdAt,
                CreatedAt = createdAt,
            });
        }

        await db.SaveChangesAsync();
        return order;
    }
}

