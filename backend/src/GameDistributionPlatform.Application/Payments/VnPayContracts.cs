using System.Text.Json.Serialization;
using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Application.Payments;

public sealed class VnPayOptions
{
    public const string SectionName = "VnPay";

    public string TmnCode { get; set; } = string.Empty;
    public string HashSecret { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
    public string ReturnUrl { get; set; } = "http://localhost:4200/checkout/vnpay-return";
    public string Version { get; set; } = "2.1.0";
    public string Command { get; set; } = "pay";
    public string CurrCode { get; set; } = "VND";
    public string Locale { get; set; } = "vn";
    public string OrderType { get; set; } = "other";
    public int ExpireMinutes { get; set; } = 15;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(TmnCode) &&
        !string.IsNullOrWhiteSpace(HashSecret) &&
        Uri.TryCreate(BaseUrl, UriKind.Absolute, out var baseUri) &&
        (baseUri.Scheme == Uri.UriSchemeHttp || baseUri.Scheme == Uri.UriSchemeHttps) &&
        Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var returnUri) &&
        (returnUri.Scheme == Uri.UriSchemeHttp || returnUri.Scheme == Uri.UriSchemeHttps);
}

public sealed record CreateVnPayPaymentResponse(
    Guid OrderId,
    Guid PaymentId,
    string PaymentUrl,
    DateTime ExpiresAtUtc);

public sealed record VnPayConfirmResponse(
    Guid OrderId,
    string OrderCode,
    OrderStatus OrderStatus,
    PaymentStatus PaymentStatus,
    string Currency,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.WriteAsString)]
    decimal Amount,
    bool OwnershipGranted,
    bool AlreadyProcessed,
    string ResponseCode,
    string? TransactionNo,
    string Message);

public sealed record VnPayIpnResponse(
    [property: JsonPropertyName("RspCode")] string RspCode,
    [property: JsonPropertyName("Message")] string Message);

public interface IVnPayService
{
    Task<CreateVnPayPaymentResponse> CreatePaymentUrlAsync(
        Guid userId,
        Guid orderId,
        string? clientIp,
        CancellationToken cancellationToken);

    Task<VnPayConfirmResponse> ConfirmReturnAsync(
        Guid userId,
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken);

    Task<VnPayIpnResponse> ProcessIpnAsync(
        IReadOnlyDictionary<string, string> queryParameters,
        CancellationToken cancellationToken);
}

