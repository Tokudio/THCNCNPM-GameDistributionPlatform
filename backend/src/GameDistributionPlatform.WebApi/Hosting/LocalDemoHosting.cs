using System.Globalization;
using System.Text.RegularExpressions;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

namespace GameDistributionPlatform.WebApi.Hosting;

internal sealed partial class LocalDemoHosting(bool verifyOnly, string? connectionString)
{
    private const string DemoDatabase = "GameDistributionPlatform_Demo";
    private static readonly string[] SpaRoutes =
        ["store", "checkout", "login", "register", "library", "wishlist", "profile", "admin", "access-denied"];

    public bool VerifyOnly { get; } = verifyOnly;
    public string? ConnectionString { get; } = connectionString;

    public static LocalDemoHosting? Configure(WebApplicationBuilder builder, bool forwardingEnabled)
    {
        var configuration = builder.Configuration;
        var root = builder.Environment.ContentRootPath;
        var packaged = File.Exists(Path.Combine(root, "local-demo.release"));
        var mode = configuration["LocalDemo:Mode"];
        if (!packaged && mode is null) return null;

        if (!packaged || !File.Exists(Path.Combine(root, "wwwroot", "index.html")) || mode is not ("Demo" or "Verify"))
            throw new InvalidOperationException("Local Demo cần thư mục publish đầy đủ và LocalDemo:Mode là Demo hoặc Verify.");

        if (!builder.Environment.IsDevelopment() || forwardingEnabled ||
            configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
            throw new InvalidOperationException("Local Demo chỉ chạy trong Development với Kestrel HTTPS trực tiếp trên loopback.");

        if (!int.TryParse(configuration["LocalDemo:Port"], NumberStyles.None, CultureInfo.InvariantCulture, out var port) ||
            port is < 1024 or > 65535)
            throw new InvalidOperationException("LocalDemo:Port phải nằm trong khoảng 1024 đến 65535.");

        var connection = mode == "Demo" ? ReadDemoConnection(configuration) : null;
        builder.WebHost.PreferHostingUrls(false);
        builder.WebHost.ConfigureKestrel(options => options.ListenLocalhost(port, listener => listener.UseHttps()));
        builder.Services.PostConfigure<HostFilteringOptions>(options =>
        {
            options.AllowedHosts = ["localhost"];
            options.AllowEmptyHosts = false;
            options.IncludeFailureMessage = false;
        });

        return new LocalDemoHosting(mode == "Verify", connection);
    }

    public async Task VerifyDatabaseAsync(AppDbContext db)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var cancellation = deadline.Token;
        try
        {
            await db.Database.OpenConnectionAsync(cancellation);
            bool expectedTarget;
            await using (var command = db.Database.GetDbConnection().CreateCommand())
            {
                command.CommandText = """
                    SELECT DB_NAME(), CONVERT(nvarchar(128), SERVERPROPERTY('MachineName')),
                           CONVERT(nvarchar(40), CONNECTIONPROPERTY('net_transport'));
                    """;
                await using var result = await command.ExecuteReaderAsync(cancellation);
                expectedTarget = await result.ReadAsync(cancellation) &&
                    result.GetString(0) == DemoDatabase &&
                    result.GetString(1).Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase) &&
                    result.GetString(2) == "Shared memory";
            }

            if (!expectedTarget)
                throw new InvalidOperationException("SQL Server không xác nhận đúng Demo Database trên máy local.");

            var applied = await db.Database.GetAppliedMigrationsAsync(cancellation);
            if (!applied.SequenceEqual(db.Database.GetMigrations()))
                throw new InvalidOperationException("Migration history của Demo Database chưa khớp với bản Release.");
        }
        catch (Exception error) when (error is SqlException or OperationCanceledException)
        {
            throw new InvalidOperationException("Không thể xác minh Demo Database. Kiểm tra SQL Server, kết nối và schema đã được phê duyệt.");
        }
    }

    public static void UseAngularFiles(WebApplication app)
    {
        // Frontend được copy sau publish, nên phục vụ file trực tiếp từ web root của artifact.
        var webRoot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
        var files = new PhysicalFileProvider(webRoot);
        app.Lifetime.ApplicationStopped.Register(files.Dispose);
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings.Remove(".zip");
        contentTypes.Mappings.Remove(".map");
        var options = new StaticFileOptions
        {
            FileProvider = files,
            ContentTypeProvider = contentTypes,
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                headers.CacheControl = HashedBundleName().IsMatch(context.File.Name)
                    ? "public,max-age=31536000,immutable" : "no-cache";
                headers["X-Content-Type-Options"] = "nosniff";
            }
        };

        app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api") &&
            !context.Request.Path.StartsWithSegments("/health"), branch => branch.UseStaticFiles(options));
        app.MapFallbackToFile("/", "index.html", options);
        foreach (var route in SpaRoutes)
            app.MapFallbackToFile($"/{route}/{{**path:nonfile}}", "index.html", options);
    }

    private static string ReadDemoConnection(IConfiguration configuration)
    {
        var configured = configuration.GetConnectionString("LocalDemo");
        if (string.IsNullOrWhiteSpace(configured))
            throw new InvalidOperationException("Thiếu ConnectionStrings:LocalDemo. Demo Database cần được chuẩn bị riêng.");

        SqlConnectionStringBuilder connection;
        try
        {
            connection = new SqlConnectionStringBuilder(configured);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("ConnectionStrings:LocalDemo không phải cấu hình SQL Server hợp lệ.");
        }

        if (connection.InitialCatalog != DemoDatabase || connection.AttachDBFilename.Length != 0)
            throw new InvalidOperationException($"ConnectionStrings:LocalDemo phải chỉ định đúng {DemoDatabase}.");

        var server = connection.DataSource.Trim();
        if (server.StartsWith("lpc:", StringComparison.OrdinalIgnoreCase)) server = server[4..];
        var machine = server.Split('\\', 2)[0];
        if (machine != "." && !machine.Equals("localhost", StringComparison.OrdinalIgnoreCase) &&
            !machine.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("ConnectionStrings:LocalDemo phải trỏ tới SQL Server trên máy local.");

        connection.DataSource = "lpc:" + server;
        return connection.ConnectionString;
    }

    [GeneratedRegex(@"^[a-zA-Z0-9_-]+-[A-Z0-9]{8}\.(js|css)$")]
    private static partial Regex HashedBundleName();
}
