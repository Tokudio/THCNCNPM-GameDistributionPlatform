using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/support")]
public sealed class SupportChatController(ISupportChatService support) : ControllerBase
{
    [HttpGet("conversation")]
    public Task<SupportConversationDetailDto> GetConversation(
        [FromQuery] DateTime? before = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default) =>
        support.GetOrCreateUserConversationAsync(UserId(), before, limit, cancellationToken);

    [HttpPost("messages")]
    public async Task<ActionResult<SupportMessageDto>> SendMessage(
        [FromBody] SendSupportMessageRequest request,
        CancellationToken cancellationToken)
    {
        var message = await support.SendUserMessageAsync(UserId(), request.Content, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, message);
    }

    [HttpPost("conversation/read")]
    public async Task<IActionResult> MarkRead(CancellationToken cancellationToken)
    {
        await support.MarkReadByUserAsync(UserId(), cancellationToken);
        return NoContent();
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
        ? userId : throw new UnauthorizedException("Invalid user identifier in authentication token.");
}

