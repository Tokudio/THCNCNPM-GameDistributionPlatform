using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GameDistributionPlatform.WebApi.Hubs;

[Authorize]
public sealed class SupportChatHub : Hub
{
    public const string Route = "/hubs/support-chat";
    public const string AdminsGroup = "admins";
    public const string ReceiveMessageEvent = "ReceiveSupportMessage";
    public const string ConversationUpdatedEvent = "ConversationUpdated";
    public const string AdminNotificationReceivedEvent = "AdminNotificationReceived";

    public static string UserGroup(Guid userId) => $"user:{userId:D}";

    public override async Task OnConnectedAsync()
    {
        var userIdRaw = Context.User?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (Guid.TryParse(userIdRaw, out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        }

        if (Context.User?.IsInRole("Admin") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminsGroup);
        }

        await base.OnConnectedAsync();
    }
}

