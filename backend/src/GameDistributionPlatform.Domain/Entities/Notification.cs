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

    public static Notification CreateRefundDecision(
        Guid userId,
        Guid refundRequestId,
        string gameTitle,
        decimal amount,
        bool approved,
        string? adminNote,
        DateTime createdAtUtc)
    {
        var type = approved ? NotificationType.RefundApproved : NotificationType.RefundRejected;
        var title = approved ? "Hoàn tiền thành công" : "Yêu cầu hoàn tiền bị từ chối";
        var formattedAmount = amount.ToString("#,##0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
        var message = approved
            ? $"Yêu cầu hoàn tiền cho {gameTitle} đã được duyệt. {formattedAmount} ₫ đã được cộng vào Ví của bạn và game đã được gỡ khỏi thư viện."
            : string.IsNullOrWhiteSpace(adminNote)
                ? $"Yêu cầu hoàn tiền cho {gameTitle} đã bị từ chối. Trò chơi vẫn được giữ trong thư viện của bạn."
                : $"Yêu cầu hoàn tiền cho {gameTitle} đã bị từ chối: {adminNote.Trim()}";
        if (message.Length > 500) message = message[..497] + "...";

        return new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = type,
            Title = title,
            Message = message,
            TargetUrl = approved ? "/wallet" : "/orders",
            EventKey = $"refund:{refundRequestId:N}:{(int)type}",
            CreatedAtUtc = createdAtUtc,
        };
    }
}
