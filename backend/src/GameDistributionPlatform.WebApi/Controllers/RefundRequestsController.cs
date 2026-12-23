using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Refunds;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class RefundRequestsController(IRefundService refunds, ILogger<RefundRequestsController> logger) : ControllerBase
{
    [HttpPost("api/v1/orders/{orderId:guid}/refund-requests")]
    public async Task<ActionResult<RefundRequestDto>> CreateForOrder(
        Guid orderId,
        CreateRefundRequestBody request,
        CancellationToken cancellationToken)
    {
        var created = await refunds.CreateAsync(UserId(), orderId, request.Reason, cancellationToken);
        logger.LogInformation("Created refund request {RefundRequestId} for order {OrderId}.", created.Id, created.OrderId);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("api/v1/refund-requests/my")]
    public Task<PageResponse<RefundRequestDto>> GetMine(
        [FromQuery] RefundQuery query,
        CancellationToken cancellationToken) =>
        refunds.GetMineAsync(UserId(), query, cancellationToken);

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
        ? userId
        : throw new UnauthorizedException("Invalid user identifier in authentication token.");
}

