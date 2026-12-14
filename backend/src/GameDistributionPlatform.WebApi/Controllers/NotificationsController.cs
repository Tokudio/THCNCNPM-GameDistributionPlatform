using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/notifications")]
public sealed class NotificationsController(INotificationService notifications) : ControllerBase
{
    [HttpGet]
    public Task<NotificationPage> Get([FromQuery] NotificationQuery query, CancellationToken cancellationToken) =>
        notifications.GetAsync(UserId(), query, cancellationToken);

    [HttpGet("unread-count")]
    public Task<NotificationUnreadCount> UnreadCount(CancellationToken cancellationToken) =>
        notifications.GetUnreadCountAsync(UserId(), cancellationToken);

    [HttpPatch("{id:guid}/read")]
    public Task<NotificationResponse> MarkRead(Guid id, CancellationToken cancellationToken) =>
        notifications.MarkAsReadAsync(UserId(), id, cancellationToken);

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        await notifications.MarkAllAsReadAsync(UserId(), cancellationToken);
        return NoContent();
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId) && userId != Guid.Empty
        ? userId : throw new UnauthorizedException("Invalid user identifier in authentication token.");
}
