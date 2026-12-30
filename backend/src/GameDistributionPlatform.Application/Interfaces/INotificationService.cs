using GameDistributionPlatform.Application.DTOs;

namespace GameDistributionPlatform.Application.Interfaces;

public interface INotificationService
{
    Task<NotificationPage> GetAsync(Guid userId, NotificationQuery query, CancellationToken cancellationToken);
    Task<NotificationUnreadCount> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken);
    Task<NotificationResponse> MarkAsReadAsync(Guid userId, Guid id, CancellationToken cancellationToken);
    Task MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken);
}

public interface IAdminNotificationBroadcaster
{
    Task NotifyAdminsAsync(CancellationToken cancellationToken);
}

public interface IAdminNotificationDispatcher
{
    Task NotifyWalletTopupCreatedAsync(
        Guid requesterUserId,
        Guid topupId,
        decimal amount,
        string currency,
        DateTime createdAtUtc,
        CancellationToken cancellationToken);

    Task NotifySupportMessageAsync(
        Guid senderUserId,
        Guid conversationId,
        Guid messageId,
        string senderDisplay,
        string messageContent,
        DateTime createdAtUtc,
        CancellationToken cancellationToken);
}
