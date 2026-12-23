using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.WebApi.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize(Roles = SeedConstants.AppRoles.Admin)]
[ServiceFilter(typeof(WalletFeatureGate))]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/admin/wallet")]
public sealed class AdminWalletController(
    IWalletService wallet,
    IWalletTopupService topups,
    IWalletOperationReader receipts,
    WalletOptions options)
    : ControllerBase
{
    [HttpGet("topups")]
    public async Task<WalletPage<AdminWalletTopupResponse>> Topups([FromQuery] WalletTopupStatus? status,
        [FromQuery] WalletPageQuery query, CancellationToken cancellationToken)
    {
        var adminId = WalletRequest.UserId(User);
        var page = await wallet.GetAdminTopupsAsync(status, query, cancellationToken);
        return new WalletPage<AdminWalletTopupResponse>(
            page.Items.Select(item => WithReviewFlags(item, adminId)).ToArray(),
            page.NextCursor);
    }

    [HttpGet("topups/{id:guid}")]
    public async Task<AdminWalletTopupResponse> Topup(Guid id, CancellationToken cancellationToken)
    {
        var adminId = WalletRequest.UserId(User);
        var item = await wallet.GetAdminTopupAsync(id, cancellationToken);
        return WithReviewFlags(item, adminId);
    }

    [HttpPost("topups/{id:guid}/review")]
    public Task<WalletOperationReceipt> Review(Guid id, ReviewWalletTopupRequest request,
        CancellationToken cancellationToken) =>
        topups.ReviewAsync(WalletRequest.UserId(User), id, WalletRequest.Key(Request), request, cancellationToken);

    [HttpGet("operations/{operation}")]
    public Task<WalletOperationReceipt> Operation(string operation, CancellationToken cancellationToken) =>
        receipts.GetAsync(WalletRequest.UserId(User), WalletRequestFingerprint.ParseOperation(operation, admin: true),
            WalletRequest.Key(Request), cancellationToken);

    private AdminWalletTopupResponse WithReviewFlags(AdminWalletTopupResponse item, Guid adminId)
    {
        var allowSelfReview = options.CanSelfReview;
        var canReview = item.Topup.Status == WalletTopupStatus.Pending && (allowSelfReview || item.UserId != adminId);
        return item with { CanReview = canReview, AllowSelfReview = allowSelfReview };
    }
}
