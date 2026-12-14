using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Domain.Entities;

public sealed class Notification
{
    private Notification() { }

    public Notification(Guid userId, Guid orderId, Guid gameId, string gameTitle, NotificationType type, DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Type = type;
        CreatedAtUtc = createdAtUtc;
        TargetUrl = $"/library/{gameId:D}";
        EventKey = $"order:{orderId:N}:{(int)type}";
        (Title, Message) = type switch
        {
            NotificationType.MockPurchase => ("Mua game thành công",
                $"Bạn đã mua thành công {gameTitle}. Game đã được thêm vào thư viện."),
            NotificationType.FreeClaim => ("Nhận game thành công", $"{gameTitle} đã được thêm vào thư viện của bạn."),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public NotificationType Type { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public string? TargetUrl { get; private set; }
    public string? EventKey { get; private set; }
    public bool IsRead { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ReadAtUtc { get; private set; }
}
