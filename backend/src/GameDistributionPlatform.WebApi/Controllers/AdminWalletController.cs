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
public sealed class AdminWalletController(IWalletService wallet, IWalletTopupService topups, IWalletOperationReader receipts)
    : ControllerBase
{
    [HttpGet("topups")]
    public Task<WalletPage<AdminWalletTopupResponse>> Topups([FromQuery] WalletTopupStatus? status,
        [FromQuery] WalletPageQuery query, CancellationToken cancellationToken) =>
        wallet.GetAdminTopupsAsync(status, query, cancellationToken);

    [HttpGet("topups/{id:guid}")]
    public Task<AdminWalletTopupResponse> Topup(Guid id, CancellationToken cancellationToken) =>
        wallet.GetAdminTopupAsync(id, cancellationToken);

    [HttpPost("topups/{id:guid}/review")]
    public Task<WalletOperationReceipt> Review(Guid id, ReviewWalletTopupRequest request,
        CancellationToken cancellationToken) =>
        topups.ReviewAsync(WalletRequest.UserId(User), id, WalletRequest.Key(Request), request, cancellationToken);

    [HttpGet("operations/{operation}")]
    public Task<WalletOperationReceipt> Operation(string operation, CancellationToken cancellationToken) =>
        receipts.GetAsync(WalletRequest.UserId(User), WalletRequestFingerprint.ParseOperation(operation, admin: true),
            WalletRequest.Key(Request), cancellationToken);
}
