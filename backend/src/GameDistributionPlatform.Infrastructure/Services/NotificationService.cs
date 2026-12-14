using System.Globalization;
using System.Linq.Expressions;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class NotificationService(AppDbContext db, TimeProvider clock) : INotificationService
{
    private static readonly Expression<Func<Notification, NotificationResponse>> Response = notification =>
        new(notification.Id, notification.Type, notification.Title, notification.Message, notification.TargetUrl,
            notification.IsRead, DateTime.SpecifyKind(notification.CreatedAtUtc, DateTimeKind.Utc),
            notification.ReadAtUtc.HasValue ? DateTime.SpecifyKind(notification.ReadAtUtc.Value, DateTimeKind.Utc) : null);

    internal void StageEntitlement(Order order, OrderItem item, NotificationType type, DateTime createdAtUtc) =>
        db.Notifications.Add(new Notification(order.UserId, order.Id, item.GameId, item.GameTitle, type, createdAtUtc));

    public async Task<NotificationPage> GetAsync(Guid userId, NotificationQuery query, CancellationToken cancellationToken)
    {
        CatalogInput.Validate(query);
        var owned = Owned(userId);
        if (query.Cursor is not null)
        {
            var (createdAt, id) = ReadCursor(query.Cursor);
            owned = owned.Where(notification => notification.CreatedAtUtc < createdAt ||
                (notification.CreatedAtUtc == createdAt && notification.Id.CompareTo(id) < 0));
        }

        var page = await owned.OrderByDescending(notification => notification.CreatedAtUtc)
            .ThenByDescending(notification => notification.Id).Take(query.Limit + 1)
            .Select(Response).ToListAsync(cancellationToken);
        if (page.Count <= query.Limit) return new NotificationPage(page, null);

        page.RemoveAt(query.Limit);
        var last = page[^1];
        var cursor = string.Create(CultureInfo.InvariantCulture, $"{last.CreatedAtUtc.Ticks:x16}.{last.Id:N}");
        return new NotificationPage(page, cursor);
    }

    public async Task<NotificationUnreadCount> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken) =>
        new(await Owned(userId).CountAsync(notification => !notification.IsRead, cancellationToken));

    public async Task<NotificationResponse> MarkAsReadAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var notification = Owned(userId).Where(row => row.Id == id);
        await MarkReadAsync(notification, cancellationToken);
        return await notification.Select(Response).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Notification was not found.");
    }

    public async Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken) =>
        await MarkReadAsync(Owned(userId), cancellationToken);

    private IQueryable<Notification> Owned(Guid userId) => db.Notifications.AsNoTracking()
        .Where(notification => notification.UserId == userId);

    private Task<int> MarkReadAsync(IQueryable<Notification> notifications, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return notifications.Where(notification => !notification.IsRead).ExecuteUpdateAsync(set => set
            .SetProperty(notification => notification.IsRead, true)
            .SetProperty(notification => notification.ReadAtUtc, now), cancellationToken);
    }

    private static (DateTime CreatedAt, Guid Id) ReadCursor(string value)
    {
        if (value.Length != 49 || value[16] != '.' ||
            !long.TryParse(value.AsSpan(0, 16), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < 0 || ticks > DateTime.MaxValue.Ticks ||
            !Guid.TryParseExact(value.AsSpan(17), "N", out var id))
            throw new BadRequestException("The notification cursor is invalid.");

        return (new DateTime(ticks, DateTimeKind.Utc), id);
    }
}
