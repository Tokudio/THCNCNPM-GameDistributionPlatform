using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.SqlClient;
using Microsoft.Net.Http.Headers;
using IPNetwork = System.Net.IPNetwork;

namespace GameDistributionPlatform.WebApi.Security;

internal static class DeploymentSecurity
{
    public static string[] ValidateConfiguration(IConfiguration configuration)
    {
        var hosts = configuration["AllowedHosts"]?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (hosts is null || hosts.Length == 0 || hosts.Any(host => !IsExplicitHost(host)))
            throw new InvalidOperationException("AllowedHosts phải liệt kê hostname hoặc IP cụ thể, phân cách bằng dấu chấm phẩy.");

        var allowBootstrapInProd =
            configuration.GetValue("Database:SeedRolesAndDefaultData", false) &&
            configuration.GetValue("Database:AllowProductionBootstrapAdmin", false);
        if (!allowBootstrapInProd &&
            configuration.GetSection("BootstrapAdmin").GetChildren().Any(entry => !string.IsNullOrWhiteSpace(entry.Value)))
            throw new InvalidOperationException("BootstrapAdmin chỉ được cấu hình trong Development hoặc Testing.");

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:DefaultConnection.");

        SqlConnectionStringBuilder sql;
        try
        {
            sql = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection không phải cấu hình SQL Server hợp lệ.");
        }

        var database = sql.InitialCatalog.Trim();
        if (string.IsNullOrWhiteSpace(sql.DataSource) || database.Length == 0 || sql.AttachDBFilename.Length != 0)
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection cần server và database được chỉ định rõ.");

        if (database.Equals("GameDistributionPlatformDb", StringComparison.OrdinalIgnoreCase) ||
            database.Equals("GameDistributionPlatform_Test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection phải dùng database riêng cho môi trường triển khai.");

        var allowDockerInternalTls = configuration.GetValue("Deployment:AllowDockerInternalSqlServerTls", false);
        if (sql.Encrypt == SqlConnectionEncryptOption.Optional || (sql.TrustServerCertificate && !allowDockerInternalTls))
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection phải mã hóa và xác thực chứng chỉ SQL Server.");

        return hosts;
    }

    public static string[] ReadCorsOrigins(IConfiguration configuration, bool isLocalEnvironment)
    {
        var section = configuration.GetSection("Cors:AllowedOrigins");
        var rawValues = section.GetChildren().Select(entry => entry.Value).ToList();
        if (rawValues.Count == 0 && !string.IsNullOrWhiteSpace(section.Value))
        {
            rawValues.AddRange(section.Value.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        var origins = rawValues
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (origins.Length == 0)
            return isLocalEnvironment ? ["http://localhost:4200"] : [];

        foreach (var origin in origins)
        {
            if (origin.Contains('*') ||
                !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(uri.PathAndQuery.Trim('/')) ||
                !string.IsNullOrEmpty(uri.Fragment))
            {
                throw new InvalidOperationException("Cors:AllowedOrigins chỉ chấp nhận danh sách origin http/https cụ thể (không chứa wildcard hoặc path).");
            }
        }

        return origins;
    }

    public static bool IsLoopbackHealthProbe(HttpContext context) =>
        (context.Request.Path.Equals("/health/live", StringComparison.OrdinalIgnoreCase) ||
         context.Request.Path.Equals("/health/ready", StringComparison.OrdinalIgnoreCase)) &&
        context.Connection.RemoteIpAddress is { } remote &&
        IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote);

    public static ForwardedHeadersOptions? ReadForwardedHeaders(IConfiguration configuration)
    {
        // Tùy chọn tự động của ASP.NET Core có thể bật forwarding mà không giới hạn nguồn tin cậy.
        if (string.Equals(configuration["ForwardedHeaders_Enabled"], "true", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Tắt ForwardedHeaders_Enabled và dùng cấu hình ReverseProxy với allowlist rõ ràng.");

        var proxy = configuration.GetSection("ReverseProxy");
        if (!proxy.GetValue("Enabled", false)) return null;

        const int maxHops = 10;
        var limit = proxy.GetValue("ForwardLimit", 1);
        if (limit is < 1 or > maxHops)
            throw new InvalidOperationException($"ReverseProxy:ForwardLimit phải nằm trong khoảng 1 đến {maxHops}.");

        var proxyAddresses = proxy.GetSection("KnownProxies");
        var proxyNetworks = proxy.GetSection("KnownNetworks");
        if (!string.IsNullOrWhiteSpace(proxyAddresses.Value) || !string.IsNullOrWhiteSpace(proxyNetworks.Value))
            throw new InvalidOperationException("ReverseProxy:KnownProxies và KnownNetworks phải là danh sách.");

        var addresses = proxyAddresses.GetChildren().Select(entry =>
            IPAddress.TryParse(entry.Value, out var address) && !IsUnspecified(address)
                ? address : throw new InvalidOperationException("ReverseProxy:KnownProxies chỉ nhận địa chỉ IP cụ thể.")).ToArray();
        var networks = proxyNetworks.GetChildren().Select(entry => ReadNetwork(entry.Value)).ToArray();

        if (addresses.Length == 0 && networks.Length == 0)
            throw new InvalidOperationException("ReverseProxy cần ít nhất một IP hoặc CIDR được tin cậy.");

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = limit,
            RequireHeaderSymmetry = true
        };

        // Thay danh sách loopback mặc định bằng allowlist đã được xác minh và có ít nhất một mục.
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var address in addresses) options.KnownProxies.Add(address);
        foreach (var network in networks) options.KnownIPNetworks.Add(network);
        return options;
    }

    public static void UseApiResponseSecurity(this WebApplication app) =>
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.Headers;
                    headers.CacheControl = "no-store";
                    headers[HeaderNames.XContentTypeOptions] = "nosniff";
                    headers[HeaderNames.XFrameOptions] = "DENY";
                    headers["Referrer-Policy"] = "no-referrer";
                    return Task.CompletedTask;
                });
            }

            return next(context);
        });

    private static bool IsExplicitHost(string host)
    {
        if (host.Contains('*') || host.Contains('%') || Uri.CheckHostName(host) == UriHostNameType.Unknown)
            return false;

        return !IPAddress.TryParse(host.Trim('[', ']'), out var address) || !IsUnspecified(address);
    }

    private static bool IsUnspecified(IPAddress address) =>
        address.Equals(IPAddress.IPv6Any) || (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).Equals(IPAddress.Any);

    private static IPNetwork ReadNetwork(string? value)
    {
        // IPNetwork.TryParse có thể chuẩn hóa host bits. Yêu cầu network address để tránh mở rộng allowlist ngoài ý định.
        var separator = value?.IndexOf('/') ?? -1;
        if (separator < 1 || !IPNetwork.TryParse(value, out var network) || network.PrefixLength == 0 ||
            !IPAddress.TryParse(value.AsSpan(0, separator), out var address) || !address.Equals(network.BaseAddress))
            throw new InvalidOperationException("ReverseProxy:KnownNetworks cần CIDR với network address rõ ràng và prefix khác /0.");

        return network;
    }
}
