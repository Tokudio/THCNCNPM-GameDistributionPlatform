using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Payments;
using GameDistributionPlatform.WebApi.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize]
[ServiceFilter(typeof(WalletFeatureGate))]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
[Route("api/v1/wallet/my")]
public sealed class WalletController(
    IWalletService wallet,
    IWalletTopupService topups,
    IWalletOperationReader receipts,
    IWalletVnPayTopupService? vnPayTopups = null,
    IOptions<VnPayOptions>? vnPayOptions = null)
    : ControllerBase
{
    [HttpGet]
    public async Task<WalletSummary> Get(CancellationToken cancellationToken)
    {
        var summary = await wallet.GetAsync(WalletRequest.UserId(User), cancellationToken);
        return summary with
        {
            DemoInstantTopupAvailable = DemoTopupAllowed(),
            VnPayTopupAvailable = vnPayTopups is not null && vnPayOptions?.Value.IsConfigured == true,
        };
    }

    [HttpGet("transactions")]
    public Task<WalletPage<WalletTransactionResponse>> Transactions([FromQuery] WalletPageQuery query,
        CancellationToken cancellationToken) => wallet.GetTransactionsAsync(WalletRequest.UserId(User), query, cancellationToken);

    [HttpGet("topups")]
    public Task<WalletPage<WalletTopupResponse>> Topups([FromQuery] WalletTopupStatus? status,
        [FromQuery] WalletPageQuery query, CancellationToken cancellationToken) =>
        wallet.GetTopupsAsync(WalletRequest.UserId(User), status, query, cancellationToken);

    [HttpGet("topups/{id:guid}")]
    public Task<WalletTopupResponse> Topup(Guid id, CancellationToken cancellationToken) =>
        wallet.GetTopupAsync(WalletRequest.UserId(User), id, cancellationToken);

    [HttpPost("topups")]
    public async Task<ActionResult<WalletTopupResponse>> Create(CreateWalletTopupRequest request,
        CancellationToken cancellationToken)
    {
        var receipt = await topups.CreateAsync(WalletRequest.UserId(User), WalletRequest.Key(Request), request, cancellationToken);
        return CreatedAtAction(nameof(Topup), new { id = receipt.Topup.Id }, receipt.Topup);
    }

    [HttpPost("topups/vnpay")]
    [HttpPost("/api/wallet/topups/vnpay")]
    public Task<CreateWalletVnPayTopupResponse> CreateVnPayTopup(CreateWalletTopupRequest request,
        CancellationToken cancellationToken)
    {
        if (vnPayTopups is null)
            throw WalletException.NotFound("wallet_vnpay_unavailable", "Nạp ví qua VNPay hiện chưa được cấu hình.");

        var clientIp = VnPayProtocol.NormalizeClientIp(HttpContext.Connection.RemoteIpAddress);
        return vnPayTopups.CreateAsync(WalletRequest.UserId(User), request, clientIp, cancellationToken);
    }

    [HttpPost("topups/vnpay/return")]
    [HttpPost("/api/wallet/topups/vnpay/return")]
    public Task<WalletVnPayConfirmResponse> ConfirmVnPayTopupReturn(
        [FromBody] Dictionary<string, string>? queryParameters,
        CancellationToken cancellationToken)
    {
        if (vnPayTopups is null)
            throw WalletException.NotFound("wallet_vnpay_unavailable", "Nạp ví qua VNPay hiện chưa được cấu hình.");

        return vnPayTopups.ConfirmReturnAsync(
            WalletRequest.UserId(User),
            queryParameters ?? new Dictionary<string, string>(StringComparer.Ordinal),
            cancellationToken);
    }

    [HttpPost("demo-topup")]
    public Task<WalletOperationReceipt> CreateDemoTopup(CreateWalletTopupRequest request, CancellationToken cancellationToken)
    {
        if (!DemoTopupAllowed())
            throw WalletException.NotFound("wallet_demo_unavailable", "Instant demo top-up is not available.");

        return topups.CreateDemoAsync(WalletRequest.UserId(User), WalletRequest.Key(Request), request, cancellationToken);
    }

    [HttpGet("operations/{operation}")]
    public Task<WalletOperationReceipt> Operation(string operation, CancellationToken cancellationToken) =>
        receipts.GetAsync(WalletRequest.UserId(User), WalletRequestFingerprint.ParseOperation(operation, admin: false),
            WalletRequest.Key(Request), cancellationToken);

    [HttpGet("operations/wallet-checkout")]
    public Task<WalletCheckoutReceipt> CheckoutReceipt(CancellationToken cancellationToken) =>
        receipts.GetCheckoutAsync(WalletRequest.UserId(User), WalletRequest.Key(Request), cancellationToken);

    private bool DemoTopupAllowed() => HttpContext.RequestServices.GetService<WalletHostSafety>() is
        { LocalEnvironment: true, PublishedDemo: false, LocalMainDevelopment: true, DemoInstantTopup: true } &&
        LocalMainWalletHosting.IsLoopbackRequest(HttpContext);
}

internal static class WalletRequest
{
    public static Guid UserId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) && id != Guid.Empty
            ? id : throw new WalletException(401, "wallet_invalid_identity", "Invalid wallet identity.");

    public static Guid Key(HttpRequest request)
    {
        var keys = request.Headers["Idempotency-Key"];
        return WalletRequestFingerprint.ParseKey(keys.Count == 1 ? keys[0] : null);
    }
}
