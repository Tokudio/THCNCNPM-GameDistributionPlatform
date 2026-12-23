using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Refunds;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/admin/refund-requests")]
public sealed class AdminRefundRequestsController(IRefundService refunds, ILogger<AdminRefundRequestsController> logger) : ControllerBase
{
    [HttpGet]
    public Task<PageResponse<RefundRequestDto>> List(
        [FromQuery] AdminRefundQuery query,
        CancellationToken cancellationToken) =>
        refunds.GetAdminListAsync(query, cancellationToken);

    [HttpPost("{id:guid}/approve")]
    public async Task<RefundRequestDto> Approve(
        Guid id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ApproveRefundRequestBody? request,
        CancellationToken cancellationToken)
    {
        var result = await refunds.ApproveAsync(AdminUserId(), id, request?.AdminNote, cancellationToken);
        logger.LogInformation("Admin {AdminId} approved refund request {RefundRequestId} for order {OrderId}.",
            AdminUserId(), result.Id, result.OrderId);
        return result;
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<RefundRequestDto> Reject(
        Guid id,
        RejectRefundRequestBody request,
        CancellationToken cancellationToken)
    {
        var result = await refunds.RejectAsync(AdminUserId(), id, request.AdminNote, cancellationToken);
        logger.LogInformation("Admin {AdminId} rejected refund request {RefundRequestId} for order {OrderId}.",
            AdminUserId(), result.Id, result.OrderId);
        return result;
    }

    private Guid AdminUserId() => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
        ? userId
        : throw new UnauthorizedException("Invalid user identifier in authentication token.");
}
