using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/admin/support")]
public sealed class AdminSupportChatController(ISupportChatService support) : ControllerBase
{
    [HttpGet("conversations")]
    public Task<PageResponse<SupportConversationSummaryDto>> GetConversations(
        [FromQuery] AdminSupportConversationQuery query,
        CancellationToken cancellationToken) =>
        support.GetAdminConversationsAsync(query, cancellationToken);

    [HttpGet("conversations/{id:guid}/messages")]
    public Task<SupportMessagesPageDto> GetMessages(
        Guid id,
        [FromQuery] DateTime? before = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default) =>
        support.GetAdminConversationMessagesAsync(id, before, limit, cancellationToken);

    [HttpPost("conversations/{id:guid}/messages")]
    public async Task<ActionResult<SupportMessageDto>> SendMessage(
        Guid id,
        [FromBody] SendSupportMessageRequest request,
        CancellationToken cancellationToken)
    {
        var message = await support.SendAdminMessageAsync(UserId(), id, request.Content, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, message);
    }

    [HttpPost("conversations/{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        await support.MarkReadByAdminAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPatch("conversations/{id:guid}/status")]
    public Task<SupportConversationSummaryDto> UpdateStatus(
        Guid id,
        [FromBody] UpdateSupportConversationStatusRequest request,
        CancellationToken cancellationToken) =>
        support.UpdateConversationStatusAsync(id, request.Status!.Value, cancellationToken);

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
        ? userId : throw new UnauthorizedException("Invalid user identifier in authentication token.");
}

