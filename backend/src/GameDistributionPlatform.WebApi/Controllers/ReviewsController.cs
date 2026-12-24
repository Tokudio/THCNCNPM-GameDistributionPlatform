using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v1/games/{gameId:guid}/reviews")]
public sealed class ReviewsController(IReviewService reviews) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public Task<PageResponse<ReviewResponse>> List(Guid gameId, [FromQuery] ReviewQuery query, CancellationToken ct) =>
        reviews.GetReviewsAsync(gameId, Viewer(), query, ct, includeHidden: User.IsInRole(SeedConstants.AppRoles.Admin));

    [AllowAnonymous]
    [HttpGet("summary")]
    public Task<RatingSummary> Summary(Guid gameId, CancellationToken ct) => reviews.GetRatingSummaryAsync(gameId, ct);

    [HttpGet("my")]
    public async Task<ActionResult<ReviewResponse>> Mine(Guid gameId, CancellationToken ct) =>
        (await reviews.GetMyReviewAsync(gameId, UserId(), ct)) is { } review ? Ok(review) : NoContent();

    [HttpPost]
    public async Task<ActionResult<ReviewResponse>> Create(Guid gameId, ReviewRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await reviews.CreateReviewAsync(gameId, UserId(), request, ct));

    [HttpPut("{reviewId:guid}")]
    public Task<ReviewResponse> Update(Guid gameId, Guid reviewId, ReviewRequest request, CancellationToken ct) =>
        reviews.UpdateReviewAsync(gameId, reviewId, UserId(), request, ct);

    [HttpDelete("{reviewId:guid}")]
    public async Task<IActionResult> Delete(Guid gameId, Guid reviewId, CancellationToken ct)
    {
        await reviews.DeleteReviewAsync(gameId, reviewId, UserId(), ct);
        return NoContent();
    }

    private Guid? Viewer() => User.Identity?.IsAuthenticated == true &&
        Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;
    private Guid UserId() => Viewer() ?? throw new UnauthorizedException("Invalid user identifier.");
}
