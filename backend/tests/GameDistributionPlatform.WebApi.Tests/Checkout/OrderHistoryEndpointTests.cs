using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Checkout;

public sealed class OrderHistoryEndpointTests : IDisposable
{
    private const string MyOrdersUrl = "/api/v1/orders/my";
    private readonly CustomWebApplicationFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task GetMine_WithoutToken_ReturnsUnauthorized()
    {
        using var guest = _factory.CreateClient();
        using var response = await guest.GetAsync(MyOrdersUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetMine_ReturnsRichSummaryOrderedNewestFirst_WithPagination()
    {
        var userId = await SeedUserAsync();
        var gameOld = await SeedGameAsync("Old Quest", 200_000m, 0, "https://cdn.example.test/old.jpg");
        var gameMid = await SeedGameAsync("Mid Tactics", 300_000m, 20, "https://cdn.example.test/mid.jpg");
        var gameNew = await SeedGameAsync("New Horizon", 500_000m, 10, "https://cdn.example.test/new.jpg");

        var t1 = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc);
        var t3 = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

        var orderOld = await SeedOrderAsync(userId, gameOld, OrderStatus.Cancelled, 200_000m, 200_000m, t1, null,
            (PaymentMethod.Mock, PaymentStatus.Failed, 1));
        var orderMid = await SeedOrderAsync(userId, gameMid, OrderStatus.Paid, 300_000m, 240_000m, t2, t2.AddMinutes(2),
            (PaymentMethod.Wallet, PaymentStatus.Succeeded, 1));
        var orderNew = await SeedOrderAsync(userId, gameNew, OrderStatus.Pending, 500_000m, 450_000m, t3, null);

        using var client = CreateClient(userId);

        var page1 = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>($"{MyOrdersUrl}?pageNumber=1&pageSize=2");
        Assert.NotNull(page1);
        Assert.Equal(3, page1!.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(1, page1.PageNumber);
        Assert.Equal(2, page1.Items.Count);

        var first = page1.Items[0];
        Assert.Equal(orderNew.Id, first.Id);
        Assert.Equal(orderNew.OrderCode, first.OrderCode);
        Assert.Equal(OrderStatus.Pending, first.Status);
        Assert.Equal(gameNew.Id, first.GameId);
        Assert.Equal("New Horizon", first.GameTitle);
        Assert.Equal("https://cdn.example.test/new.jpg", first.CoverImageUrl);
        Assert.Equal(500_000m, first.OriginalAmount);
        Assert.Equal(50_000m, first.DiscountAmount);
        Assert.Equal(450_000m, first.TotalAmount);
        Assert.Equal("VND", first.Currency);
        Assert.Null(first.PaymentMethod);
        Assert.Null(first.PaidAt);

        var second = page1.Items[1];
        Assert.Equal(orderMid.Id, second.Id);
        Assert.Equal(OrderStatus.Paid, second.Status);
        Assert.Equal(PaymentMethod.Wallet, second.PaymentMethod);
        Assert.Equal(PaymentStatus.Succeeded, second.PaymentStatus);
        Assert.Equal(300_000m, second.OriginalAmount);
        Assert.Equal(60_000m, second.DiscountAmount);
        Assert.Equal(240_000m, second.TotalAmount);
        Assert.NotNull(second.PaidAt);

        var page2 = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>($"{MyOrdersUrl}?pageNumber=2&pageSize=2");
        Assert.NotNull(page2);
        var last = Assert.Single(page2!.Items);
        Assert.Equal(orderOld.Id, last.Id);
        Assert.Equal(OrderStatus.Cancelled, last.Status);
        Assert.Equal(PaymentMethod.Mock, last.PaymentMethod);
        Assert.Equal(PaymentStatus.Failed, last.PaymentStatus);
    }

    [Fact]
    public async Task GetMine_FiltersByOrderStatus_AndRejectsInvalidStatus()
    {
        var userId = await SeedUserAsync();
        var game = await SeedGameAsync("Filter Game", 150_000m, 0, null);
        var baseTime = new DateTime(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

        var pending = await SeedOrderAsync(userId, game, OrderStatus.Pending, 150_000m, 150_000m, baseTime, null);
        var paid = await SeedOrderAsync(userId, game, OrderStatus.Paid, 150_000m, 150_000m, baseTime.AddMinutes(1), baseTime.AddMinutes(2),
            (PaymentMethod.VnPay, PaymentStatus.Succeeded, 1));
        var cancelled = await SeedOrderAsync(userId, game, OrderStatus.Cancelled, 150_000m, 150_000m, baseTime.AddMinutes(3), null,
            (PaymentMethod.Mock, PaymentStatus.Failed, 1));

        using var client = CreateClient(userId);

        var onlyPending = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>($"{MyOrdersUrl}?status=Pending");
        Assert.Equal(pending.Id, Assert.Single(onlyPending!.Items).Id);

        var onlyPaid = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>($"{MyOrdersUrl}?status={(int)OrderStatus.Paid}");
        Assert.Equal(paid.Id, Assert.Single(onlyPaid!.Items).Id);

        var onlyCancelled = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>($"{MyOrdersUrl}?status=Cancelled");
        Assert.Equal(cancelled.Id, Assert.Single(onlyCancelled!.Items).Id);

        using var invalid = await client.GetAsync($"{MyOrdersUrl}?status=99");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task GetMine_PrioritizesSucceededPayment_WhenOrderHasMultipleVnPayAttempts()
    {
        var userId = await SeedUserAsync();
        var game = await SeedGameAsync("Retryable Game", 250_000m, 0, null);
        var now = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

        // Attempt 1 succeeded while a higher-numbered Attempt 2 was superseded/failed.
        var order = await SeedOrderAsync(
            userId,
            game,
            OrderStatus.Paid,
            250_000m,
            250_000m,
            now,
            now.AddMinutes(1),
            (PaymentMethod.VnPay, PaymentStatus.Succeeded, 1),
            (PaymentMethod.VnPay, PaymentStatus.Failed, 2));

        using var client = CreateClient(userId);
        var page = await client.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>(MyOrdersUrl);
        var summary = Assert.Single(page!.Items);

        Assert.Equal(order.Id, summary.Id);
        Assert.Equal(PaymentMethod.VnPay, summary.PaymentMethod);
        Assert.Equal(PaymentStatus.Succeeded, summary.PaymentStatus);
    }

    [Fact]
    public async Task GetMine_And_GetById_EnforceStrictUserIsolation_AndIgnoreQueryUserId()
    {
        var userA = await SeedUserAsync();
        var userB = await SeedUserAsync();
        var game = await SeedGameAsync("Isolated Game", 120_000m, 0, null);
        var now = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);

        var orderA = await SeedOrderAsync(userA, game, OrderStatus.Paid, 120_000m, 120_000m, now, now,
            (PaymentMethod.VnPay, PaymentStatus.Succeeded, 1));
        var orderB = await SeedOrderAsync(userB, game, OrderStatus.Paid, 120_000m, 120_000m, now.AddMinutes(1), now.AddMinutes(1),
            (PaymentMethod.Wallet, PaymentStatus.Succeeded, 1));

        using var clientA = CreateClient(userA);

        // Attempting IDOR via query string userId must have no effect.
        var pageA = await clientA.GetFromJsonAsync<PageResponse<OrderSummaryResponse>>($"{MyOrdersUrl}?userId={userB}");
        Assert.NotNull(pageA);
        var onlyA = Assert.Single(pageA!.Items);
        Assert.Equal(orderA.Id, onlyA.Id);
        Assert.DoesNotContain(pageA.Items, item => item.Id == orderB.Id);

        // Attempting IDOR on detail endpoint must return 404 NotFound.
        using var detailOther = await clientA.GetAsync($"/api/v1/orders/{orderB.Id}");
        Assert.Equal(HttpStatusCode.NotFound, detailOther.StatusCode);

        // Owner can still fetch their own order detail.
        using var detailOwn = await clientA.GetAsync($"/api/v1/orders/{orderA.Id}");
        Assert.Equal(HttpStatusCode.OK, detailOwn.StatusCode);
    }

    private HttpClient CreateClient(Guid userId)
    {
        var client = _factory.CreateClient();
        var token = IntegrationTestHelper.CreateTestJwtToken(userId: userId, email: $"{userId:N}@example.test", role: "User");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Guid> SeedUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.NewGuid();
        db.Users.Add(new ApplicationUser
        {
            Id = id,
            UserName = $"hist_{id:N}@example.test",
            Email = $"hist_{id:N}@example.test",
            DisplayName = "History Buyer",
            IsActive = true,
            EmailConfirmed = true,
        });
        var roleId = await db.Roles.Where(role => role.Name == "User").Select(role => role.Id).SingleAsync();
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = id, RoleId = roleId });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<Game> SeedGameAsync(string title, decimal price, int discountPercent, string? coverImageUrl)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var game = new Game
        {
            Title = title,
            Slug = $"game-{Guid.NewGuid():N}",
            Description = "Order history test fixture.",
            Price = price,
            DiscountPercent = discountPercent,
            Currency = "VND",
            CoverImageUrl = coverImageUrl,
            Status = GameStatus.Published,
            CreatedAt = DateTime.UtcNow,
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return game;
    }

    private async Task<Order> SeedOrderAsync(
        Guid userId,
        Game game,
        OrderStatus status,
        decimal unitPrice,
        decimal totalAmount,
        DateTime createdAt,
        DateTime? paidAt,
        params (PaymentMethod Method, PaymentStatus Status, int Attempt)[] payments)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orderId = Guid.NewGuid();
        var order = new Order
        {
            Id = orderId,
            UserId = userId,
            OrderCode = $"ORD-{orderId:N}",
            Status = status,
            Currency = "VND",
            TotalAmount = totalAmount,
            CreatedAt = createdAt,
            PaidAt = paidAt,
        };
        order.Items.Add(new OrderItem
        {
            OrderId = orderId,
            GameId = game.Id,
            GameTitle = game.Title,
            UnitPrice = unitPrice,
            CreatedAt = createdAt,
        });

        foreach (var (method, paymentStatus, attempt) in payments)
        {
            order.Payments.Add(new Payment
            {
                OrderId = orderId,
                Amount = totalAmount,
                Currency = "VND",
                Method = method,
                Status = paymentStatus,
                AttemptNumber = attempt,
                IdempotencyKey = $"hist:{orderId:N}:{attempt}",
                CreatedAt = createdAt,
                CompletedAt = paymentStatus == PaymentStatus.Pending ? null : (paidAt ?? createdAt),
            });
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }
}

