using System.ComponentModel.DataAnnotations;
using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Application.DTOs;

public sealed class NotificationQuery
{
    [Range(1, 50)]
    public int Limit { get; init; } = 20;

    [StringLength(96)]
    public string? Cursor { get; init; }
}

public sealed record NotificationPage(IReadOnlyList<NotificationResponse> Items, string? NextCursor);
public sealed record NotificationUnreadCount(int Count);
public sealed record NotificationResponse(Guid Id, NotificationType Type, string Title, string Message,
    string? TargetUrl, bool IsRead, DateTime CreatedAtUtc, DateTime? ReadAtUtc);
