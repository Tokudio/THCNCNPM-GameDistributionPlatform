using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Application.Support;

public sealed record SupportMessageDto(
    Guid Id,
    Guid ConversationId,
    Guid SenderId,
    SupportSenderRole SenderRole,
    string SenderName,
    string Content,
    DateTime CreatedAt);

public sealed record SupportConversationSummaryDto(
    Guid Id,
    Guid UserId,
    string UserDisplayName,
    string UserEmail,
    SupportConversationStatus Status,
    string LastMessagePreview,
    DateTime LastMessageAt,
    int UnreadCount,
    DateTime? UserLastReadAt,
    DateTime? AdminLastReadAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record SupportConversationDetailDto(
    Guid Id,
    Guid UserId,
    SupportConversationStatus Status,
    string LastMessagePreview,
    DateTime LastMessageAt,
    int UnreadCount,
    DateTime? UserLastReadAt,
    DateTime? AdminLastReadAt,
    bool HasMoreMessages,
    IReadOnlyList<SupportMessageDto> Messages);

public sealed record SupportMessagesPageDto(
    Guid ConversationId,
    SupportConversationStatus Status,
    bool HasMore,
    IReadOnlyList<SupportMessageDto> Messages);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SendSupportMessageRequest
{
    [Required(ErrorMessage = "Vui lòng nhập nội dung tin nhắn.")]
    [StringLength(2000, MinimumLength = 1, ErrorMessage = "Nội dung tin nhắn không được vượt quá 2000 ký tự.")]
    public string Content { get; init; } = string.Empty;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UpdateSupportConversationStatusRequest
{
    [Required(ErrorMessage = "Vui lòng chọn trạng thái hội thoại.")]
    [EnumDataType(typeof(SupportConversationStatus), ErrorMessage = "Trạng thái hội thoại không hợp lệ.")]
    public SupportConversationStatus? Status { get; init; }
}

public sealed class AdminSupportConversationQuery
{
    [Range(1, 1_000_000)]
    public int PageNumber { get; init; } = 1;

    [Range(1, 50)]
    public int PageSize { get; init; } = 20;

    [StringLength(200)]
    public string? Search { get; init; }

    [EnumDataType(typeof(SupportConversationStatus))]
    public SupportConversationStatus? Status { get; init; }
}

public interface ISupportChatNotifier
{
    Task NotifyMessageAsync(
        SupportConversationSummaryDto userView,
        SupportConversationSummaryDto adminView,
        SupportMessageDto message,
        CancellationToken cancellationToken);

    Task NotifyConversationUpdatedAsync(
        SupportConversationSummaryDto userView,
        SupportConversationSummaryDto adminView,
        CancellationToken cancellationToken);
}

public interface ISupportChatService
{
    Task<SupportConversationDetailDto> GetOrCreateUserConversationAsync(
        Guid userId,
        DateTime? beforeUtc,
        int limit,
        CancellationToken cancellationToken);

    Task<SupportMessageDto> SendUserMessageAsync(
        Guid userId,
        string content,
        CancellationToken cancellationToken);

    Task MarkReadByUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<PageResponse<SupportConversationSummaryDto>> GetAdminConversationsAsync(
        AdminSupportConversationQuery query,
        CancellationToken cancellationToken);

    Task<SupportMessagesPageDto> GetAdminConversationMessagesAsync(
        Guid conversationId,
        DateTime? beforeUtc,
        int limit,
        CancellationToken cancellationToken);

    Task<SupportMessageDto> SendAdminMessageAsync(
        Guid adminUserId,
        Guid conversationId,
        string content,
        CancellationToken cancellationToken);

    Task MarkReadByAdminAsync(Guid conversationId, CancellationToken cancellationToken);

    Task<SupportConversationSummaryDto> UpdateConversationStatusAsync(
        Guid conversationId,
        SupportConversationStatus status,
        CancellationToken cancellationToken);
}

