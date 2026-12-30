using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Support;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Support;

public sealed class SupportChatTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task SupportEndpoints_RequireAuthentication_AndBlockNonAdminFromAdminRoutes()
    {
        using var guest = _factory.CreateClient();
        using (var r1 = await guest.GetAsync("/api/v1/support/conversation"))
            Assert.Equal(HttpStatusCode.Unauthorized, r1.StatusCode);
        using (var r2 = await guest.PostAsJsonAsync("/api/v1/support/messages", new { content = "Hello" }))
            Assert.Equal(HttpStatusCode.Unauthorized, r2.StatusCode);
        using (var r3 = await guest.GetAsync("/api/v1/admin/support/conversations"))
            Assert.Equal(HttpStatusCode.Unauthorized, r3.StatusCode);

        var userId = await SeedUserAsync("Regular User", "User");
        using var userClient = CreateClient(userId, "User");

        using (var a1 = await userClient.GetAsync("/api/v1/admin/support/conversations"))
            Assert.Equal(HttpStatusCode.Forbidden, a1.StatusCode);
        using (var a2 = await userClient.GetAsync($"/api/v1/admin/support/conversations/{Guid.NewGuid()}/messages"))
            Assert.Equal(HttpStatusCode.Forbidden, a2.StatusCode);
        using (var a3 = await userClient.PostAsJsonAsync($"/api/v1/admin/support/conversations/{Guid.NewGuid()}/messages", new { content = "Nope" }))
            Assert.Equal(HttpStatusCode.Forbidden, a3.StatusCode);
        using (var a4 = await userClient.PatchAsJsonAsync($"/api/v1/admin/support/conversations/{Guid.NewGuid()}/status", new { status = SupportConversationStatus.Resolved }))
            Assert.Equal(HttpStatusCode.Forbidden, a4.StatusCode);
    }

    [Fact]
    public async Task UserAndAdminFlow_TracksUnread_Resolves_AndAutoReopensWhenUserReplies()
    {
        var userId = await SeedUserAsync("Minh Player", "User");
        var adminId = await SeedUserAsync("Vault Admin", "Admin");
        using var user = CreateClient(userId, "User");
        using var admin = CreateClient(adminId, "Admin");

        // 1. User gets/creates conversation
        var initial = await user.GetFromJsonAsync<SupportConversationDetailDto>("/api/v1/support/conversation");
        Assert.NotNull(initial);
        Assert.Equal(userId, initial!.UserId);
        Assert.Equal(SupportConversationStatus.Open, initial.Status);
        Assert.Empty(initial.Messages);
        Assert.Equal(0, initial.UnreadCount);

        // 2. User sends a message
        using var userSendResp = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "Mình cần hỗ trợ đơn hàng VNPay." });
        Assert.Equal(HttpStatusCode.Created, userSendResp.StatusCode);
        var userMsg = await userSendResp.Content.ReadFromJsonAsync<SupportMessageDto>();
        Assert.NotNull(userMsg);
        Assert.Equal(SupportSenderRole.User, userMsg!.SenderRole);
        Assert.Equal(initial.Id, userMsg.ConversationId);

        // 3. Admin inbox shows UnreadCount == 1
        var inbox = await admin.GetFromJsonAsync<PageResponse<SupportConversationSummaryDto>>("/api/v1/admin/support/conversations");
        var summary = Assert.Single(inbox!.Items);
        Assert.Equal(initial.Id, summary.Id);
        Assert.Equal("Minh Player", summary.UserDisplayName);
        Assert.Equal(1, summary.UnreadCount);
        Assert.Contains("VNPay", summary.LastMessagePreview);

        // 4. Admin marks read -> UnreadCount == 0
        using (var readResp = await admin.PostAsync($"/api/v1/admin/support/conversations/{initial.Id}/read", null))
            Assert.Equal(HttpStatusCode.NoContent, readResp.StatusCode);
        var inboxAfterRead = await admin.GetFromJsonAsync<PageResponse<SupportConversationSummaryDto>>("/api/v1/admin/support/conversations");
        Assert.Equal(0, Assert.Single(inboxAfterRead!.Items).UnreadCount);

        // 5. Admin replies -> User sees 2 messages and UnreadCount == 1
        using var adminReplyResp = await admin.PostAsJsonAsync(
            $"/api/v1/admin/support/conversations/{initial.Id}/messages",
            new { content = "Chào bạn, mình đang kiểm tra đơn hàng ngay." });
        Assert.Equal(HttpStatusCode.Created, adminReplyResp.StatusCode);
        var adminMsg = await adminReplyResp.Content.ReadFromJsonAsync<SupportMessageDto>();
        Assert.Equal(SupportSenderRole.Admin, adminMsg!.SenderRole);

        var userDetail = await user.GetFromJsonAsync<SupportConversationDetailDto>("/api/v1/support/conversation");
        Assert.Equal(2, userDetail!.Messages.Count);
        Assert.Equal(1, userDetail.UnreadCount);

        // 6. User marks read -> UnreadCount == 0
        using (var userRead = await user.PostAsync("/api/v1/support/conversation/read", null))
            Assert.Equal(HttpStatusCode.NoContent, userRead.StatusCode);
        var userDetailRead = await user.GetFromJsonAsync<SupportConversationDetailDto>("/api/v1/support/conversation");
        Assert.Equal(0, userDetailRead!.UnreadCount);

        // 7. Admin resolves conversation
        using var resolveResp = await admin.PatchAsJsonAsync(
            $"/api/v1/admin/support/conversations/{initial.Id}/status",
            new { status = SupportConversationStatus.Resolved });
        Assert.Equal(HttpStatusCode.OK, resolveResp.StatusCode);
        var resolvedSummary = await resolveResp.Content.ReadFromJsonAsync<SupportConversationSummaryDto>();
        Assert.Equal(SupportConversationStatus.Resolved, resolvedSummary!.Status);

        // 8. User sends a new message -> automatically reopens conversation to Open and increments Admin unread
        using var reopenResp = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "Cho mình hỏi thêm về hóa đơn." });
        Assert.Equal(HttpStatusCode.Created, reopenResp.StatusCode);

        var reopenedInbox = await admin.GetFromJsonAsync<PageResponse<SupportConversationSummaryDto>>("/api/v1/admin/support/conversations");
        var reopened = Assert.Single(reopenedInbox!.Items);
        Assert.Equal(SupportConversationStatus.Open, reopened.Status);
        Assert.Equal(1, reopened.UnreadCount);
    }

    [Fact]
    public async Task Conversations_AreIsolatedBetweenUsers_AndAdminCanSearchAndFilter()
    {
        var userA = await SeedUserAsync("Alice Nguyen", "User");
        var userB = await SeedUserAsync("Bob Tran", "User");
        var adminId = await SeedUserAsync("Support Lead", "Admin");

        using var clientA = CreateClient(userA, "User");
        using var clientB = CreateClient(userB, "User");
        using var admin = CreateClient(adminId, "Admin");

        await clientA.PostAsJsonAsync("/api/v1/support/messages", new { content = "Secret message from Alice" });
        await clientB.PostAsJsonAsync("/api/v1/support/messages", new { content = "Secret message from Bob" });

        var convA = await clientA.GetFromJsonAsync<SupportConversationDetailDto>("/api/v1/support/conversation");
        var convB = await clientB.GetFromJsonAsync<SupportConversationDetailDto>("/api/v1/support/conversation");

        Assert.NotEqual(convA!.Id, convB!.Id);
        Assert.All(convA.Messages, m => Assert.Equal("Secret message from Alice", m.Content));
        Assert.All(convB.Messages, m => Assert.Equal("Secret message from Bob", m.Content));

        await admin.PatchAsJsonAsync(
            $"/api/v1/admin/support/conversations/{convA.Id}/status",
            new { status = SupportConversationStatus.Resolved });

        var onlyOpen = await admin.GetFromJsonAsync<PageResponse<SupportConversationSummaryDto>>(
            $"/api/v1/admin/support/conversations?status={(int)SupportConversationStatus.Open}");
        Assert.Equal(convB.Id, Assert.Single(onlyOpen!.Items).Id);

        var searchAlice = await admin.GetFromJsonAsync<PageResponse<SupportConversationSummaryDto>>(
            "/api/v1/admin/support/conversations?search=alice");
        Assert.Equal(convA.Id, Assert.Single(searchAlice!.Items).Id);
    }

    [Fact]
    public async Task MessageValidation_RejectsEmptyWhitespaceAndOver2000Chars_AndSupportsBeforeCursorPagination()
    {
        var userId = await SeedUserAsync("Cursor Tester", "User");
        var adminId = await SeedUserAsync("Admin Tester", "Admin");
        using var user = CreateClient(userId, "User");
        using var admin = CreateClient(adminId, "Admin");

        using (var empty = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "" }))
            Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using (var whitespace = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "    \n\t " }))
            Assert.Equal(HttpStatusCode.BadRequest, whitespace.StatusCode);
        using (var tooLong = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = new string('a', 2001) }))
            Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        for (var i = 1; i <= 5; i++)
        {
            using var resp = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = $"Message #{i}" });
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        }

        var latest = await user.GetFromJsonAsync<SupportConversationDetailDto>("/api/v1/support/conversation?limit=2");
        Assert.True(latest!.HasMoreMessages);
        Assert.Equal(new[] { "Message #4", "Message #5" }, latest.Messages.Select(m => m.Content).ToArray());

        var before = Uri.EscapeDataString(latest.Messages[0].CreatedAt.ToString("O"));
        var older = await admin.GetFromJsonAsync<SupportMessagesPageDto>(
            $"/api/v1/admin/support/conversations/{latest.Id}/messages?before={before}&limit=2");
        Assert.True(older!.HasMore);
        Assert.Equal(new[] { "Message #2", "Message #3" }, older.Messages.Select(m => m.Content).ToArray());

        // Admin validation also rejects whitespace/too long
        using var adminTooLong = await admin.PostAsJsonAsync(
            $"/api/v1/admin/support/conversations/{latest.Id}/messages",
            new { content = new string('b', 2001) });
        Assert.Equal(HttpStatusCode.BadRequest, adminTooLong.StatusCode);
    }

    [Fact]
    public async Task UserSupportMessagesNotifyActiveAdminsAndCoalesceConsecutiveUnreadMessages()
    {
        var userId = await SeedUserAsync("Minh Player", "User");
        var adminId = await SeedUserAsync("Vault Admin", "Admin");
        var inactiveAdminId = await SeedUserAsync("Inactive Admin", "Admin", active: false);
        using var user = CreateClient(userId, "User");
        using var admin = CreateClient(adminId, "Admin");

        // Send 3 consecutive messages while Admin has NOT read the notification yet.
        SupportMessageDto? msg1;
        using (var r1 = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "Chào admin, mình cần hỏi đơn hàng." }))
        {
            Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
            msg1 = await r1.Content.ReadFromJsonAsync<SupportMessageDto>();
        }
        using (var r2 = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "Mã đơn là ORD-12345." }))
            Assert.Equal(HttpStatusCode.Created, r2.StatusCode);
        using (var r3 = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "Nhờ admin kiểm tra sớm giúp mình nhé!" }))
            Assert.Equal(HttpStatusCode.Created, r3.StatusCode);

        var conversationId = msg1!.ConversationId;

        // Active Admin receives exactly 1 coalesced unread notification pointing to the exact conversation.
        var unread = await admin.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count");
        Assert.Equal(1, unread!.Count);

        var page = await admin.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        var note = Assert.Single(page!.Items);
        Assert.Equal(NotificationType.AdminSupportMessage, note.Type);
        Assert.False(note.IsRead);
        Assert.Equal($"/admin/support?conversationId={conversationId:D}", note.TargetUrl);
        Assert.Contains("Minh Player", note.Message);
        Assert.Contains("Nhờ admin kiểm tra sớm giúp mình nhé!", note.Message);

        // User and inactive Admin receive 0 admin notifications.
        var userUnread = await user.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count");
        Assert.Equal(0, userUnread!.Count);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(0, await db.Notifications.CountAsync(n => n.UserId == inactiveAdminId));
        }

        // Once Admin marks the notification read, a subsequent message creates a fresh unread notification.
        using (var markRead = await admin.PatchAsync($"/api/v1/notifications/{note.Id:D}/read", null))
            Assert.Equal(HttpStatusCode.OK, markRead.StatusCode);
        Assert.Equal(0, (await admin.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count"))!.Count);

        using (var r4 = await user.PostAsJsonAsync("/api/v1/support/messages", new { content = "Mình gửi thêm ảnh hóa đơn." }))
            Assert.Equal(HttpStatusCode.Created, r4.StatusCode);

        Assert.Equal(1, (await admin.GetFromJsonAsync<NotificationUnreadCount>("/api/v1/notifications/unread-count"))!.Count);
        var pageAfter = await admin.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        Assert.Equal(2, pageAfter!.Items.Count);
        Assert.False(pageAfter.Items[0].IsRead);
        Assert.Contains("Mình gửi thêm ảnh hóa đơn.", pageAfter.Items[0].Message);
        Assert.True(pageAfter.Items[1].IsRead);
    }

    private HttpClient CreateClient(Guid userId, string role)
    {
        var client = _factory.CreateClient();
        var token = IntegrationTestHelper.CreateTestJwtToken(userId: userId, email: $"{userId:N}@example.test", role: role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Guid> SeedUserAsync(string displayName, string role, bool active = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = Guid.NewGuid();
        var email = $"{role.ToLowerInvariant()}_{id:N}@example.test";
        db.Users.Add(new ApplicationUser
        {
            Id = id,
            UserName = email,
            Email = email,
            DisplayName = displayName,
            IsActive = active,
            EmailConfirmed = true,
        });
        var roleId = await db.Roles.Where(r => r.Name == role).Select(r => r.Id).SingleAsync();
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = id, RoleId = roleId });
        await db.SaveChangesAsync();
        return id;
    }
}

