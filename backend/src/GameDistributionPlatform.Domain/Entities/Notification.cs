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

    public static Notification CreateAdminWalletTopupRequest(
        Guid adminUserId,
        Guid topupId,
        string requesterDisplay,
        decimal amount,
        string currency,
        DateTime createdAtUtc)
    {
        var sender = string.IsNullOrWhiteSpace(requesterDisplay) ? "Người dùng" : requesterDisplay.Trim();
        var formattedAmount = amount.ToString("#,##0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
        var unit = string.Equals(currency, "VND", StringComparison.OrdinalIgnoreCase) ? "₫" : currency;
        var message = $"{sender} vừa gửi yêu cầu nạp {formattedAmount} {unit} cần duyệt.";
        if (message.Length > 500) message = message[..497] + "...";

        return new Notification
        {
            Id = Guid.NewGuid(),
            UserId = adminUserId,
            Type = NotificationType.AdminWalletTopupRequest,
            Title = "Yêu cầu nạp tiền mới",
            Message = message,
            TargetUrl = $"/admin/wallet/topups/{topupId:D}",
            EventKey = $"admin:topup:{topupId:N}",
            CreatedAtUtc = createdAtUtc,
        };
    }

    public static Notification CreateAdminSupportMessage(
        Guid adminUserId,
        Guid conversationId,
        Guid messageId,
        string senderDisplay,
        string messageContent,
        DateTime createdAtUtc) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = adminUserId,
            Type = NotificationType.AdminSupportMessage,
            Title = "Tin nhắn hỗ trợ mới",
            Message = BuildAdminSupportMessage(senderDisplay, messageContent),
            TargetUrl = $"/admin/support?conversationId={conversationId:D}",
            EventKey = $"admin:support:{conversationId:N}:msg:{messageId:N}",
            CreatedAtUtc = createdAtUtc,
        };

    public void UpdateAdminSupportMessage(string senderDisplay, string messageContent, DateTime updatedAtUtc)
    {
        if (IsRead || Type != NotificationType.AdminSupportMessage)
        {
            throw new InvalidOperationException("Only unread support notifications can be coalesced.");
        }

        Message = BuildAdminSupportMessage(senderDisplay, messageContent);
        CreatedAtUtc = updatedAtUtc > CreatedAtUtc ? updatedAtUtc : CreatedAtUtc.AddMilliseconds(1);
    }

    public static Notification CreateWalletVnPayTopupCredited(
        Guid userId,
        Guid vnPayTopupId,
        decimal amount,
        string? providerTransactionNo,
        DateTime createdAtUtc)
    {
        var formattedAmount = amount.ToString("#,##0.##", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));
        var suffix = string.IsNullOrWhiteSpace(providerTransactionNo)
            ? string.Empty
            : $" (Mã GD VNPay: {providerTransactionNo.Trim()})";
        var message = $"Bạn đã nạp thành công {formattedAmount} ₫ vào Ví qua VNPay{suffix}.";
        if (message.Length > 500) message = message[..497] + "...";

        return new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = NotificationType.WalletVnPayTopupCredited,
            Title = "Nạp ví VNPay thành công",
            Message = message,
            TargetUrl = "/wallet",
            EventKey = $"wallet:vnpay:{vnPayTopupId:N}:credited",
            CreatedAtUtc = createdAtUtc,
        };
    }

    private static string BuildAdminSupportMessage(string senderDisplay, string messageContent)
    {
        var sender = string.IsNullOrWhiteSpace(senderDisplay) ? "Người dùng" : senderDisplay.Trim();
        var singleLine = string.Join(' ', (messageContent ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var excerpt = singleLine.Length <= 180 ? singleLine : singleLine[..177] + "...";
        var message = $"{sender} vừa gửi tin nhắn hỗ trợ: \"{excerpt}\"";
        return message.Length <= 500 ? message : message[..497] + "...";
    }
}
