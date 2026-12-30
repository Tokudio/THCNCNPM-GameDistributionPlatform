using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class VnPayController(
    IVnPayService vnPay,
    ILogger<VnPayController> logger,
    IWalletVnPayTopupService? walletVnPay = null) : ControllerBase
{
    [Authorize]
    [HttpPost("api/v1/orders/{id:guid}/vnpay-payment")]
    public async Task<CreateVnPayPaymentResponse> CreatePaymentUrl(Guid id, CancellationToken cancellationToken)
    {
        var clientIp = VnPayProtocol.NormalizeClientIp(HttpContext.Connection.RemoteIpAddress);
        var result = await vnPay.CreatePaymentUrlAsync(UserId(), id, clientIp, cancellationToken);
        logger.LogInformation("Created VNPay payment attempt {PaymentId} for order {OrderId}.", result.PaymentId, result.OrderId);
        return result;
    }

    [Authorize]
    [HttpPost("api/v1/payments/vnpay/return")]
    public async Task<VnPayConfirmResponse> ConfirmReturn(
        [FromBody] Dictionary<string, string>? queryParameters,
        CancellationToken cancellationToken)
    {
        var result = await vnPay.ConfirmReturnAsync(
            UserId(),
            queryParameters ?? new Dictionary<string, string>(StringComparer.Ordinal),
            cancellationToken);
        logger.LogInformation(
            "Processed VNPay return for order {OrderId} with status {PaymentStatus} (alreadyProcessed={AlreadyProcessed}).",
            result.OrderId, result.PaymentStatus, result.AlreadyProcessed);
        return result;
    }

    [AllowAnonymous]
    [HttpGet("api/v1/payments/vnpay/ipn")]
    public async Task<ActionResult<VnPayIpnResponse>> Ipn(CancellationToken cancellationToken)
    {
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in Request.Query)
        {
            var value = pair.Value.ToString();
            if (!string.IsNullOrEmpty(pair.Key) && !string.IsNullOrEmpty(value))
            {
                query[pair.Key] = value;
            }
        }

        query.TryGetValue("vnp_TxnRef", out var txnRef);
        var result = walletVnPay is not null && VnPayTopup.TryParseTxnRef(txnRef, out _)
            ? await walletVnPay.ProcessIpnAsync(query, cancellationToken)
            : await vnPay.ProcessIpnAsync(query, cancellationToken);
        logger.LogInformation("Processed VNPay IPN with RspCode {RspCode}.", result.RspCode);
        return Ok(result);
    }

    private Guid UserId() => Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
        ? userId : throw new UnauthorizedException("Invalid user identifier in authentication token.");
}

