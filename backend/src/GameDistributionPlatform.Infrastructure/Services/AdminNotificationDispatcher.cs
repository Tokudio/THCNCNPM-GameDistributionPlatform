using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class AdminNotificationDispatcher(
    IServiceScopeFactory scopes,
    ILogger<AdminNotificationDispatcher> logger,
    IAdminNotificationBroadcaster? broadcaster = null) : IAdminNotificationDispatcher
{
    public async Task NotifyWalletTopupCreatedAsync(
        Guid requesterUserId,
        Guid topupId,
        decimal amount,
        string currency,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var adminIds = await GetActiveAdminIdsAsync(db, excludeUserId: requesterUserId, cancellationToken);
            if (adminIds.Count == 0) return;

            var requesterDisplay = await GetRequesterDisplayAsync(db, requesterUserId, cancellationToken);
            var eventKey = $"admin:topup:{topupId:N}";
            var alreadyNotified = await db.Notifications.AsNoTracking()
                .Where(n => adminIds.Contains(n.UserId) && n.EventKey == eventKey)
                .Select(n => n.UserId)
                .ToListAsync(cancellationToken);
            var existingSet = alreadyNotified.ToHashSet();

            var added = false;
            foreach (var adminId in adminIds)
            {
                if (existingSet.Contains(adminId)) continue;
                db.Notifications.Add(Notification.CreateAdminWalletTopupRequest(
                    adminId, topupId, requesterDisplay, amount, currency, EnsureUtc(createdAtUtc)));
                added = true;
            }

            if (!added) return;
            await db.SaveChangesAsync(cancellationToken);
            await BroadcastSafeAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Failed to dispatch admin wallet top-up notification ({ExceptionType}).", ex.GetType().Name);
        }
    }

    public async Task NotifySupportMessageAsync(
        Guid senderUserId,
        Guid conversationId,
        Guid messageId,
        string senderDisplay,
        string messageContent,
        DateTime createdAtUtc,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var adminIds = await GetActiveAdminIdsAsync(db, excludeUserId: senderUserId, cancellationToken);
            if (adminIds.Count == 0) return;

            var targetUrl = $"/admin/support?conversationId={conversationId:D}";
            var existingUnread = await db.Notifications
                .Where(n => adminIds.Contains(n.UserId) &&
                    n.Type == NotificationType.AdminSupportMessage &&
                    !n.IsRead &&
                    n.TargetUrl == targetUrl)
                .OrderByDescending(n => n.CreatedAtUtc)
                .ToListAsync(cancellationToken);

            var unreadByAdmin = existingUnread
                .GroupBy(n => n.UserId)
                .ToDictionary(group => group.Key, group => group.First());

            var utc = EnsureUtc(createdAtUtc);
            foreach (var adminId in adminIds)
            {
                if (unreadByAdmin.TryGetValue(adminId, out var existing))
                {
                    existing.UpdateAdminSupportMessage(senderDisplay, messageContent, utc);
                }
                else
                {
                    db.Notifications.Add(Notification.CreateAdminSupportMessage(
                        adminId, conversationId, messageId, senderDisplay, messageContent, utc));
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await BroadcastSafeAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Failed to dispatch admin support notification ({ExceptionType}).", ex.GetType().Name);
        }
    }

    private async Task BroadcastSafeAsync(CancellationToken cancellationToken)
    {
        if (broadcaster is null) return;
        try
        {
            await broadcaster.NotifyAdminsAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Failed to broadcast admin notification via SignalR ({ExceptionType}).", ex.GetType().Name);
        }
    }

    private static Task<List<Guid>> GetActiveAdminIdsAsync(AppDbContext db, Guid excludeUserId, CancellationToken cancellationToken) =>
        (from user in db.Users.AsNoTracking()
         join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId
         join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
         where user.IsActive && role.NormalizedName == "ADMIN" && user.Id != excludeUserId
         select user.Id)
        .Distinct()
        .ToListAsync(cancellationToken);

    private static async Task<string> GetRequesterDisplayAsync(AppDbContext db, Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(row => row.Id == userId)
            .Select(row => new { row.DisplayName, row.Email, row.UserName })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null) return "Người dùng";
        if (!string.IsNullOrWhiteSpace(user.DisplayName)) return user.DisplayName.Trim();
        if (!string.IsNullOrWhiteSpace(user.Email)) return user.Email.Trim();
        if (!string.IsNullOrWhiteSpace(user.UserName)) return user.UserName.Trim();
        return "Người dùng";
    }

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}

