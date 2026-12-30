using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Support;
using Microsoft.AspNetCore.SignalR;

namespace GameDistributionPlatform.WebApi.Hubs;

public sealed class SignalRSupportChatNotifier(IHubContext<SupportChatHub> hubContext)
    : ISupportChatNotifier, IAdminNotificationBroadcaster
{
    public async Task NotifyMessageAsync(
        SupportConversationSummaryDto userView,
        SupportConversationSummaryDto adminView,
        SupportMessageDto message,
        CancellationToken cancellationToken)
    {
        var userGroup = SupportChatHub.UserGroup(userView.UserId);
        await Task.WhenAll(
            hubContext.Clients.Group(userGroup).SendAsync(SupportChatHub.ReceiveMessageEvent, message, cancellationToken),
            hubContext.Clients.Group(SupportChatHub.AdminsGroup).SendAsync(SupportChatHub.ReceiveMessageEvent, message, cancellationToken),
            hubContext.Clients.Group(userGroup).SendAsync(SupportChatHub.ConversationUpdatedEvent, userView, cancellationToken),
            hubContext.Clients.Group(SupportChatHub.AdminsGroup).SendAsync(SupportChatHub.ConversationUpdatedEvent, adminView, cancellationToken));
    }

    public async Task NotifyConversationUpdatedAsync(
        SupportConversationSummaryDto userView,
        SupportConversationSummaryDto adminView,
        CancellationToken cancellationToken)
    {
        var userGroup = SupportChatHub.UserGroup(userView.UserId);
        await Task.WhenAll(
            hubContext.Clients.Group(userGroup).SendAsync(SupportChatHub.ConversationUpdatedEvent, userView, cancellationToken),
            hubContext.Clients.Group(SupportChatHub.AdminsGroup).SendAsync(SupportChatHub.ConversationUpdatedEvent, adminView, cancellationToken));
    }

    public Task NotifyAdminsAsync(CancellationToken cancellationToken) =>
        hubContext.Clients.Group(SupportChatHub.AdminsGroup)
            .SendAsync(SupportChatHub.AdminNotificationReceivedEvent, cancellationToken);
}

