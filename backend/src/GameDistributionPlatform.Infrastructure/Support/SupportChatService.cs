using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Support;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Support;

public sealed class SupportChatService(
    AppDbContext db,
    TimeProvider clock,
    ISupportChatNotifier notifier,
    IAdminNotificationDispatcher? adminNotifications = null) : ISupportChatService
{
    private const int DefaultLimit = 50;
    private const int MaxLimit = 100;
    private const int MaxContentLength = 2000;
    private const int MaxPreviewLength = 200;

    public async Task<SupportConversationDetailDto> GetOrCreateUserConversationAsync(
        Guid userId,
        DateTime? beforeUtc,
        int limit,
        CancellationToken cancellationToken)
    {
        await EnsureActiveUserAsync(userId, cancellationToken);
        var conversation = await GetOrCreateConversationEntityAsync(userId, cancellationToken);
        var take = ClampLimit(limit);

        var (messages, hasMore) = await LoadMessagesAsync(conversation.Id, beforeUtc, take, cancellationToken);
        var unread = await CountUnreadAsync(conversation.Id, SupportSenderRole.Admin, conversation.UserLastReadAt, cancellationToken);

        return new SupportConversationDetailDto(
            conversation.Id,
            conversation.UserId,
            conversation.Status,
            conversation.LastMessagePreview,
            SpecifyUtc(conversation.LastMessageAt),
            unread,
            SpecifyUtc(conversation.UserLastReadAt),
            SpecifyUtc(conversation.AdminLastReadAt),
            hasMore,
            messages);
    }

    public async Task<SupportMessageDto> SendUserMessageAsync(
        Guid userId,
        string content,
        CancellationToken cancellationToken)
    {
        var sender = await EnsureActiveUserAsync(userId, cancellationToken);
        var normalized = ValidateContent(content);
        var conversation = await GetOrCreateConversationEntityAsync(userId, cancellationToken);

        var nowUtc = NextTimestamp(conversation);
        var message = new SupportMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            SenderId = userId,
            SenderRole = SupportSenderRole.User,
            Content = normalized,
            CreatedAt = nowUtc,
        };

        conversation.Status = SupportConversationStatus.Open;
        conversation.LastMessagePreview = BuildPreview(normalized);
        conversation.LastMessageAt = nowUtc;
        conversation.UserLastReadAt = nowUtc;
        conversation.UpdatedAt = nowUtc;

        db.SupportMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        var dto = ToMessageDto(message, sender.DisplayName);
        var (userView, adminView) = await BuildSummaryViewsAsync(conversation, sender, cancellationToken);
        if (adminNotifications is not null)
        {
            var senderLabel = !string.IsNullOrWhiteSpace(sender.DisplayName)
                ? sender.DisplayName
                : (!string.IsNullOrWhiteSpace(sender.Email) ? sender.Email : "Người dùng");
            await adminNotifications.NotifySupportMessageAsync(
                userId,
                conversation.Id,
                message.Id,
                senderLabel,
                normalized,
                nowUtc,
                cancellationToken);
        }
        await notifier.NotifyMessageAsync(userView, adminView, dto, cancellationToken);
        return dto;
    }

    public async Task MarkReadByUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await EnsureActiveUserAsync(userId, cancellationToken);
        var conversation = await db.SupportConversations
            .SingleOrDefaultAsync(row => row.UserId == userId, cancellationToken);
        if (conversation is null)
        {
            return;
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var readAt = nowUtc < conversation.LastMessageAt ? conversation.LastMessageAt : nowUtc;
        conversation.UserLastReadAt = readAt;
        conversation.UpdatedAt = nowUtc;
        await db.SaveChangesAsync(cancellationToken);

        var (userView, adminView) = await BuildSummaryViewsAsync(conversation, user, cancellationToken);
        await notifier.NotifyConversationUpdatedAsync(userView, adminView, cancellationToken);
    }

    public async Task<PageResponse<SupportConversationSummaryDto>> GetAdminConversationsAsync(
        AdminSupportConversationQuery query,
        CancellationToken cancellationToken)
    {
        var pageNumber = Math.Clamp(query.PageNumber, 1, 1_000_000);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        var baseQuery =
            from conversation in db.SupportConversations.AsNoTracking()
            join user in db.Users.AsNoTracking() on conversation.UserId equals user.Id
            select new
            {
                Conversation = conversation,
                DisplayName = user.DisplayName,
                Email = user.Email ?? user.UserName ?? string.Empty,
            };

        if (query.Status.HasValue)
        {
            var status = query.Status.Value;
            baseQuery = baseQuery.Where(row => row.Conversation.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            baseQuery = baseQuery.Where(row =>
                row.DisplayName.ToLower().Contains(term) ||
                row.Email.ToLower().Contains(term) ||
                row.Conversation.LastMessagePreview.ToLower().Contains(term));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        var pageRows = await baseQuery
            .OrderByDescending(row => row.Conversation.LastMessageAt)
            .ThenByDescending(row => row.Conversation.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var conversationIds = pageRows.Select(row => row.Conversation.Id).ToArray();
        var userMessages = conversationIds.Length == 0
            ? []
            : await db.SupportMessages.AsNoTracking()
                .Where(msg => conversationIds.Contains(msg.ConversationId) && msg.SenderRole == SupportSenderRole.User)
                .Select(msg => new { msg.ConversationId, msg.CreatedAt })
                .ToListAsync(cancellationToken);

        var messagesByConversation = userMessages
            .GroupBy(item => item.ConversationId)
            .ToDictionary(group => group.Key, group => group.Select(x => x.CreatedAt).ToArray());

        var items = pageRows.Select(row =>
        {
            var conv = row.Conversation;
            var unread = 0;
            if (messagesByConversation.TryGetValue(conv.Id, out var timestamps))
            {
                unread = conv.AdminLastReadAt.HasValue
                    ? timestamps.Count(ts => ts > conv.AdminLastReadAt.Value)
                    : timestamps.Length;
            }

            return new SupportConversationSummaryDto(
                conv.Id,
                conv.UserId,
                row.DisplayName,
                row.Email,
                conv.Status,
                conv.LastMessagePreview,
                SpecifyUtc(conv.LastMessageAt),
                unread,
                SpecifyUtc(conv.UserLastReadAt),
                SpecifyUtc(conv.AdminLastReadAt),
                SpecifyUtc(conv.CreatedAt),
                SpecifyUtc(conv.UpdatedAt));
        }).ToList();

        return new PageResponse<SupportConversationSummaryDto>(
            pageNumber,
            pageSize,
            totalCount,
            (int)Math.Ceiling((decimal)totalCount / pageSize),
            items);
    }

    public async Task<SupportMessagesPageDto> GetAdminConversationMessagesAsync(
        Guid conversationId,
        DateTime? beforeUtc,
        int limit,
        CancellationToken cancellationToken)
    {
        var conversation = await db.SupportConversations.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == conversationId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hội thoại hỗ trợ.");

        var (messages, hasMore) = await LoadMessagesAsync(conversation.Id, beforeUtc, ClampLimit(limit), cancellationToken);
        return new SupportMessagesPageDto(conversation.Id, conversation.Status, hasMore, messages);
    }

    public async Task<SupportMessageDto> SendAdminMessageAsync(
        Guid adminUserId,
        Guid conversationId,
        string content,
        CancellationToken cancellationToken)
    {
        var admin = await EnsureActiveUserAsync(adminUserId, cancellationToken);
        var normalized = ValidateContent(content);

        var conversation = await db.SupportConversations
            .SingleOrDefaultAsync(row => row.Id == conversationId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hội thoại hỗ trợ.");

        var customer = await LoadUserSummaryAsync(conversation.UserId, cancellationToken);
        var nowUtc = NextTimestamp(conversation);

        var message = new SupportMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            SenderId = adminUserId,
            SenderRole = SupportSenderRole.Admin,
            Content = normalized,
            CreatedAt = nowUtc,
        };

        conversation.LastMessagePreview = BuildPreview(normalized);
        conversation.LastMessageAt = nowUtc;
        conversation.AdminLastReadAt = nowUtc;
        conversation.UpdatedAt = nowUtc;

        db.SupportMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        var dto = ToMessageDto(message, string.IsNullOrWhiteSpace(admin.DisplayName) ? "Admin" : admin.DisplayName);
        var (userView, adminView) = await BuildSummaryViewsAsync(conversation, customer, cancellationToken);
        await notifier.NotifyMessageAsync(userView, adminView, dto, cancellationToken);
        return dto;
    }

    public async Task MarkReadByAdminAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var conversation = await db.SupportConversations
            .SingleOrDefaultAsync(row => row.Id == conversationId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hội thoại hỗ trợ.");

        var customer = await LoadUserSummaryAsync(conversation.UserId, cancellationToken);
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        conversation.AdminLastReadAt = nowUtc < conversation.LastMessageAt ? conversation.LastMessageAt : nowUtc;
        conversation.UpdatedAt = nowUtc;
        await db.SaveChangesAsync(cancellationToken);

        var (userView, adminView) = await BuildSummaryViewsAsync(conversation, customer, cancellationToken);
        await notifier.NotifyConversationUpdatedAsync(userView, adminView, cancellationToken);
    }

    public async Task<SupportConversationSummaryDto> UpdateConversationStatusAsync(
        Guid conversationId,
        SupportConversationStatus status,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(status))
        {
            throw new BadRequestException("Trạng thái hội thoại không hợp lệ.");
        }

        var conversation = await db.SupportConversations
            .SingleOrDefaultAsync(row => row.Id == conversationId, cancellationToken)
            ?? throw new NotFoundException("Không tìm thấy hội thoại hỗ trợ.");

        var customer = await LoadUserSummaryAsync(conversation.UserId, cancellationToken);
        conversation.Status = status;
        conversation.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(cancellationToken);

        var (userView, adminView) = await BuildSummaryViewsAsync(conversation, customer, cancellationToken);
        await notifier.NotifyConversationUpdatedAsync(userView, adminView, cancellationToken);
        return adminView;
    }

    private async Task<SupportConversation> GetOrCreateConversationEntityAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var existing = await db.SupportConversations
            .SingleOrDefaultAsync(row => row.UserId == userId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var created = new SupportConversation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = SupportConversationStatus.Open,
            LastMessagePreview = string.Empty,
            LastMessageAt = nowUtc,
            UserLastReadAt = nowUtc,
            AdminLastReadAt = nowUtc,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc,
        };

        db.SupportConversations.Add(created);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return created;
        }
        catch (DbUpdateException)
        {
            db.Entry(created).State = EntityState.Detached;
            return await db.SupportConversations
                .SingleAsync(row => row.UserId == userId, cancellationToken);
        }
    }

    private async Task<(IReadOnlyList<SupportMessageDto> Messages, bool HasMore)> LoadMessagesAsync(
        Guid conversationId,
        DateTime? beforeUtc,
        int take,
        CancellationToken cancellationToken)
    {
        var query =
            from msg in db.SupportMessages.AsNoTracking()
            join user in db.Users.AsNoTracking() on msg.SenderId equals user.Id into users
            from sender in users.DefaultIfEmpty()
            where msg.ConversationId == conversationId
            select new
            {
                Message = msg,
                SenderName = sender != null ? sender.DisplayName : null,
            };

        if (beforeUtc.HasValue)
        {
            var cutoff = beforeUtc.Value.Kind == DateTimeKind.Utc
                ? beforeUtc.Value
                : DateTime.SpecifyKind(beforeUtc.Value, DateTimeKind.Utc);
            query = query.Where(row => row.Message.CreatedAt < cutoff);
        }

        var fetched = await query
            .OrderByDescending(row => row.Message.CreatedAt)
            .ThenByDescending(row => row.Message.Id)
            .Take(take + 1)
            .ToListAsync(cancellationToken);

        var hasMore = fetched.Count > take;
        if (hasMore)
        {
            fetched.RemoveAt(fetched.Count - 1);
        }

        fetched.Reverse();
        var items = fetched.Select(row => ToMessageDto(
            row.Message,
            string.IsNullOrWhiteSpace(row.SenderName)
                ? (row.Message.SenderRole == SupportSenderRole.Admin ? "Admin" : "Người dùng")
                : row.SenderName!)).ToList();

        return (items, hasMore);
    }

    private async Task<(SupportConversationSummaryDto UserView, SupportConversationSummaryDto AdminView)> BuildSummaryViewsAsync(
        SupportConversation conversation,
        UserSummary user,
        CancellationToken cancellationToken)
    {
        var userUnread = await CountUnreadAsync(conversation.Id, SupportSenderRole.Admin, conversation.UserLastReadAt, cancellationToken);
        var adminUnread = await CountUnreadAsync(conversation.Id, SupportSenderRole.User, conversation.AdminLastReadAt, cancellationToken);

        var userView = new SupportConversationSummaryDto(
            conversation.Id,
            conversation.UserId,
            user.DisplayName,
            user.Email,
            conversation.Status,
            conversation.LastMessagePreview,
            SpecifyUtc(conversation.LastMessageAt),
            userUnread,
            SpecifyUtc(conversation.UserLastReadAt),
            SpecifyUtc(conversation.AdminLastReadAt),
            SpecifyUtc(conversation.CreatedAt),
            SpecifyUtc(conversation.UpdatedAt));

        var adminView = userView with { UnreadCount = adminUnread };
        return (userView, adminView);
    }

    private Task<int> CountUnreadAsync(
        Guid conversationId,
        SupportSenderRole fromRole,
        DateTime? lastReadAt,
        CancellationToken cancellationToken)
    {
        var query = db.SupportMessages.AsNoTracking()
            .Where(msg => msg.ConversationId == conversationId && msg.SenderRole == fromRole);
        if (lastReadAt.HasValue)
        {
            var cutoff = lastReadAt.Value;
            query = query.Where(msg => msg.CreatedAt > cutoff);
        }

        return query.CountAsync(cancellationToken);
    }

    private DateTime NextTimestamp(SupportConversation conversation)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var floor = conversation.LastMessageAt;
        if (conversation.UserLastReadAt.HasValue && conversation.UserLastReadAt.Value > floor)
        {
            floor = conversation.UserLastReadAt.Value;
        }
        if (conversation.AdminLastReadAt.HasValue && conversation.AdminLastReadAt.Value > floor)
        {
            floor = conversation.AdminLastReadAt.Value;
        }

        return nowUtc > floor ? nowUtc : floor.AddMilliseconds(1);
    }

    private async Task<UserSummary> EnsureActiveUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(row => row.Id == userId && row.IsActive)
            .Select(row => new UserSummary(row.DisplayName, row.Email ?? row.UserName ?? string.Empty))
            .SingleOrDefaultAsync(cancellationToken);

        return user ?? throw new UnauthorizedException("User account not found or is inactive.");
    }

    private async Task<UserSummary> LoadUserSummaryAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(row => row.Id == userId)
            .Select(row => new UserSummary(row.DisplayName, row.Email ?? row.UserName ?? string.Empty))
            .SingleOrDefaultAsync(cancellationToken);

        return user ?? new UserSummary("Người dùng", string.Empty);
    }

    private static string ValidateContent(string? content)
    {
        var trimmed = content?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new BadRequestException("Nội dung tin nhắn không được để trống.");
        }

        if (trimmed.Length > MaxContentLength)
        {
            throw new BadRequestException($"Nội dung tin nhắn không được vượt quá {MaxContentLength} ký tự.");
        }

        return trimmed;
    }

    private static string BuildPreview(string content)
    {
        var singleLine = string.Join(' ', content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return singleLine.Length <= MaxPreviewLength
            ? singleLine
            : $"{singleLine[..(MaxPreviewLength - 3)]}...";
    }

    private static int ClampLimit(int limit) =>
        limit <= 0 ? DefaultLimit : Math.Min(limit, MaxLimit);

    private static SupportMessageDto ToMessageDto(SupportMessage msg, string senderName) =>
        new(msg.Id, msg.ConversationId, msg.SenderId, msg.SenderRole, senderName, msg.Content, SpecifyUtc(msg.CreatedAt));

    private static DateTime SpecifyUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? SpecifyUtc(DateTime? value) =>
        value.HasValue ? SpecifyUtc(value.Value) : null;

    private sealed record UserSummary(string DisplayName, string Email);
}

