using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using GameDistributionPlatform.Application.Payments;

namespace GameDistributionPlatform.Infrastructure.Payments;

public sealed record BuiltVnPayUrl(string PaymentUrl, DateTime ExpiresAtUtc, string SecureHash);

public static class VnPayProtocol
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static string NormalizeClientIp(IPAddress? remoteIp)
    {
        if (remoteIp is null)
        {
            return "127.0.0.1";
        }

        var normalized = remoteIp.IsIPv4MappedToIPv6 ? remoteIp.MapToIPv4() : remoteIp;
        if (IPAddress.IsLoopback(normalized) || normalized.AddressFamily != AddressFamily.InterNetwork)
        {
            return "127.0.0.1";
        }

        return normalized.ToString();
    }

    public static string NormalizeClientIp(string? rawIp)
    {
        if (string.IsNullOrWhiteSpace(rawIp))
        {
            return "127.0.0.1";
        }

        return IPAddress.TryParse(rawIp.Trim(), out var parsed)
            ? NormalizeClientIp(parsed)
            : "127.0.0.1";
    }

    public static long ToVnPayAmount(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "VNPay amount must be greater than zero.");
        }

        var scaled = amount * 100m;
        if (scaled != decimal.Truncate(scaled))
        {
            throw new ArgumentException("VNPay amount cannot contain fractional minor units after multiplying by 100.", nameof(amount));
        }

        return checked((long)scaled);
    }

    public static string FormatVietnamTime(DateTimeOffset utcNow) =>
        utcNow.ToOffset(VietnamOffset).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    public static BuiltVnPayUrl BuildPaymentUrl(
        VnPayOptions options,
        string txnRef,
        decimal amount,
        string orderInfo,
        string? clientIp,
        DateTimeOffset utcNow,
        string? returnUrlOverride = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.IsConfigured)
        {
            throw new InvalidOperationException("VNPay options are incomplete.");
        }

        if (string.IsNullOrWhiteSpace(txnRef))
        {
            throw new ArgumentException("Transaction reference is required.", nameof(txnRef));
        }

        var returnUrl = string.IsNullOrWhiteSpace(returnUrlOverride)
            ? options.ReturnUrl.Trim()
            : returnUrlOverride.Trim();
        var expireMinutes = options.ExpireMinutes > 0 ? options.ExpireMinutes : 15;
        var expiresAt = utcNow.AddMinutes(expireMinutes);
        var vnPayAmount = ToVnPayAmount(amount);

        var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = string.IsNullOrWhiteSpace(options.Version) ? "2.1.0" : options.Version.Trim(),
            ["vnp_Command"] = string.IsNullOrWhiteSpace(options.Command) ? "pay" : options.Command.Trim(),
            ["vnp_TmnCode"] = options.TmnCode.Trim(),
            ["vnp_Amount"] = vnPayAmount.ToString(CultureInfo.InvariantCulture),
            ["vnp_CreateDate"] = FormatVietnamTime(utcNow),
            ["vnp_CurrCode"] = string.IsNullOrWhiteSpace(options.CurrCode) ? "VND" : options.CurrCode.Trim(),
            ["vnp_IpAddr"] = NormalizeClientIp(clientIp),
            ["vnp_Locale"] = string.IsNullOrWhiteSpace(options.Locale) ? "vn" : options.Locale.Trim(),
            ["vnp_OrderInfo"] = string.IsNullOrWhiteSpace(orderInfo) ? $"Thanh toan don hang {txnRef}" : orderInfo.Trim(),
            ["vnp_OrderType"] = string.IsNullOrWhiteSpace(options.OrderType) ? "other" : options.OrderType.Trim(),
            ["vnp_ReturnUrl"] = returnUrl,
            ["vnp_TxnRef"] = txnRef.Trim(),
            ["vnp_ExpireDate"] = FormatVietnamTime(expiresAt),
        };

        var query = BuildEncodedQueryString(sorted);
        var secureHash = ComputeHmacSha512(options.HashSecret.Trim(), query);
        var separator = options.BaseUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        var paymentUrl = $"{options.BaseUrl.Trim()}{separator}{query}&vnp_SecureHash={secureHash}";

        return new BuiltVnPayUrl(paymentUrl, expiresAt.UtcDateTime, secureHash);
    }

    public static bool VerifySignature(IReadOnlyDictionary<string, string> queryParameters, string hashSecret)
    {
        if (queryParameters is null || queryParameters.Count == 0 || string.IsNullOrWhiteSpace(hashSecret))
        {
            return false;
        }

        string? providedHash = null;
        var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var pair in queryParameters)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrEmpty(pair.Value))
            {
                continue;
            }

            if (pair.Key.Equals("vnp_SecureHash", StringComparison.OrdinalIgnoreCase))
            {
                providedHash = pair.Value.Trim();
                continue;
            }

            if (pair.Key.Equals("vnp_SecureHashType", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!pair.Key.StartsWith("vnp_", StringComparison.Ordinal))
            {
                continue;
            }

            sorted[pair.Key] = pair.Value;
        }

        if (string.IsNullOrWhiteSpace(providedHash) || sorted.Count == 0)
        {
            return false;
        }

        byte[] providedBytes;
        try
        {
            providedBytes = Convert.FromHexString(providedHash);
        }
        catch (FormatException)
        {
            return false;
        }

        if (providedBytes.Length != 64)
        {
            return false;
        }

        var rawData = BuildEncodedQueryString(sorted);
        var expectedBytes = ComputeHmacSha512Bytes(hashSecret.Trim(), rawData);
        return CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    public static string BuildEncodedQueryString(SortedDictionary<string, string> sortedParameters)
    {
        var builder = new StringBuilder();
        foreach (var pair in sortedParameters)
        {
            if (string.IsNullOrEmpty(pair.Value))
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append('&');
            }

            builder.Append(WebUtility.UrlEncode(pair.Key));
            builder.Append('=');
            builder.Append(WebUtility.UrlEncode(pair.Value));
        }

        return builder.ToString();
    }

    public static string ComputeHmacSha512(string secret, string data) =>
        Convert.ToHexStringLower(ComputeHmacSha512Bytes(secret, data));

    private static byte[] ComputeHmacSha512Bytes(string secret, string data)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var dataBytes = Encoding.UTF8.GetBytes(data);
        using var hmac = new HMACSHA512(keyBytes);
        return hmac.ComputeHash(dataBytes);
    }

    public static string MapResponseMessage(string? responseCode) => responseCode switch
    {
        "00" => "Thanh toán VNPay thành công.",
        "07" => "Giao dịch bị nghi ngờ gian lận hoặc bất thường.",
        "09" => "Thẻ/Tài khoản chưa đăng ký dịch vụ InternetBanking tại ngân hàng.",
        "10" => "Xác thực thông tin thẻ/tài khoản không đúng quá 3 lần.",
        "11" => "Đã hết hạn chờ thanh toán. Vui lòng thực hiện lại giao dịch.",
        "12" => "Thẻ/Tài khoản của khách hàng bị khóa.",
        "13" => "Nhập sai mật khẩu xác thực giao dịch (OTP).",
        "24" => "Khách hàng đã hủy giao dịch thanh toán.",
        "51" => "Tài khoản không đủ số dư để thực hiện giao dịch.",
        "65" => "Tài khoản đã vượt quá hạn mức giao dịch trong ngày.",
        "75" => "Ngân hàng thanh toán đang bảo trì.",
        "79" => "Nhập sai mật khẩu thanh toán quá số lần quy định.",
        _ => string.IsNullOrWhiteSpace(responseCode)
            ? "Thanh toán VNPay thất bại."
            : $"Thanh toán VNPay thất bại (mã lỗi {responseCode})."
    };
}

