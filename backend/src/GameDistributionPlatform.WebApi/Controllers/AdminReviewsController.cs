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
[Authorize(Roles = SeedConstants.AppRoles.Admin)]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/admin/reviews")]
public sealed class AdminReviewsController(IReviewService reviews) : ControllerBase
{
    [HttpPost("{id:guid}/hide")]
    public Task<ReviewResponse> Hide(Guid id, [FromBody] HideReviewRequest? request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var adminId))
        {
            throw new UnauthorizedException("Phiên quản trị không còn hiệu lực.");
        }

        return reviews.HideReviewAsync(id, adminId, request?.Reason, ct);
    }

    [HttpPost("{id:guid}/restore")]
    public Task<ReviewResponse> Restore(Guid id, CancellationToken ct) =>
        reviews.RestoreReviewAsync(id, ct);
}

