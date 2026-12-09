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
[Route("api/v1/wishlist/my")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class WishlistController(IUserWishlistService wishlist) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PageResponse<WishlistItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PageResponse<WishlistItemResponse>> Get([FromQuery] WishlistQuery query, CancellationToken cancellationToken) =>
        wishlist.GetMineAsync(UserId(), query, cancellationToken);

    [HttpGet("{gameId:guid}")]
    [ProducesResponseType<WishlistMembershipResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<WishlistMembershipResponse> GetMembership(Guid gameId, CancellationToken cancellationToken) =>
        wishlist.GetMembershipAsync(UserId(), gameId, cancellationToken);

    [HttpGet("status")]
    [ProducesResponseType<WishlistStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<WishlistStatusResponse> GetStatus([FromQuery] Guid[] gameIds, CancellationToken cancellationToken) =>
        wishlist.GetStatusAsync(UserId(), gameIds, cancellationToken);

    [HttpPost("{gameId:guid}")]
    [ProducesResponseType<WishlistMembershipResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<WishlistMembershipResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WishlistMembershipResponse>> Add(Guid gameId, CancellationToken cancellationToken)
    {
        var result = await wishlist.AddAsync(UserId(), gameId, cancellationToken);
        return result.Created
            ? CreatedAtAction(nameof(GetMembership), new { gameId }, result.Membership)
            : Ok(result.Membership);
    }

    [HttpDelete("{gameId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Remove(Guid gameId, CancellationToken cancellationToken)
    {
        await wishlist.RemoveAsync(UserId(), gameId, cancellationToken);
        return NoContent();
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
        ? userId : throw new UnauthorizedException("Invalid user identifier in authentication token.");
}
