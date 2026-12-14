using GameDistributionPlatform.Application.DTOs;

namespace GameDistributionPlatform.Application.Interfaces;

public interface INotificationService
{
    Task<NotificationPage> GetAsync(Guid userId, NotificationQuery query, CancellationToken cancellationToken);
    Task<NotificationUnreadCount> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken);
    Task<NotificationResponse> MarkAsReadAsync(Guid userId, Guid id, CancellationToken cancellationToken);
    Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken);
}
