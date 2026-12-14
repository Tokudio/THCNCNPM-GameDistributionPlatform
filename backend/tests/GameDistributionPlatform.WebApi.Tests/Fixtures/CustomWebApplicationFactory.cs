using System.Text;
using System.Xml.Linq;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace GameDistributionPlatform.WebApi.Tests.Fixtures;

/// <summary>
/// Custom WebApplicationFactory khởi tạo môi trường Integration Test biệt lập cho WebApi.
/// Sử dụng SQLite In-Memory thay thế hoàn toàn SQL Server trước khi DatabaseSeeder chạy.
/// Quản lý vòng đời SqliteConnection và cấu hình JWT giả định độc lập.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string TestJwtIssuer = "GameDistributionPlatformTestIssuer";
    public const string TestJwtAudience = "GameDistributionPlatformTestAudience";
    public static readonly string TestJwtSigningKey = Convert.ToBase64String(
        Encoding.UTF8.GetBytes("TestSigningKeyForIntegrationTestsOnly1234567890!"));

    // Chuỗi này chỉ dùng để validate cấu hình. Fixture thay SQL Server bằng SQLite trước khi host chạy.
    protected const string TestSqlSettings =
        "Server=tcp:127.0.0.1,1;Initial Catalog=IsolatedWebApiFixture;Integrated Security=True;Encrypt=True;Connect Timeout=1";

    private SqliteConnection? _sqliteConnection;
    protected virtual string TestEnvironment => "Testing";
    protected virtual bool IndependentConnections => false;
    protected virtual string SqliteConnectionString => IndependentConnections
        ? $"Data Source=checkout-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False"
        : "Data Source=:memory:";

    public CustomWebApplicationFactory()
    {
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    protected virtual Dictionary<string, string?> GetTestSettings() => new()
    {
        ["Jwt:Issuer"] = TestJwtIssuer,
        ["Jwt:Audience"] = TestJwtAudience,
        ["Jwt:SigningKey"] = TestJwtSigningKey,
        ["Jwt:ExpiryMinutes"] = "60",
        ["ConnectionStrings:DefaultConnection"] = TestSqlSettings,
        ["AllowedHosts"] = "localhost",
        ["BootstrapAdmin:Email"] = "",
        ["BootstrapAdmin:Password"] = "",
        ["BootstrapAdmin:DisplayName"] = "",
        ["ForwardedHeaders_Enabled"] = "false",
        ["ReverseProxy:Enabled"] = "false",
        ["HttpSecurity:HstsEnabled"] = "false"
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(TestEnvironment);

        var settings = GetTestSettings();
        foreach (var setting in settings) builder.UseSetting(setting.Key, setting.Value);
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(settings));

        builder.ConfigureServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.Configure<KeyManagementOptions>(options => options.XmlRepository = new FixtureKeyRepository());

            // 1. Loại bỏ các Service Registration liên quan đến SQL Server Provider cho AppDbContext
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<AppDbContext>();

            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();

            // 2. Mở kết nối SQLite In-Memory và giữ mở trong suốt vòng đời Test Host
            var connectionString = SqliteConnectionString;
            _sqliteConnection = new SqliteConnection(connectionString);
            _sqliteConnection.Open();

            // 3. Khởi tạo schema SQLite bằng EnsureCreated() trước khi DatabaseSeeder chạy
            var sqliteOptions = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_sqliteConnection)
                .Options;

            using (var initialContext = new AppDbContext(sqliteOptions))
            {
                // Fail-fast guard: Kiểm tra Database Provider thực tế phải là SQLite
                if (!initialContext.Database.IsSqlite())
                {
                    throw new InvalidOperationException("Fail-fast guard: Database Provider is NOT SQLite!");
                }

                initialContext.Database.EnsureCreated();
                PrepareFixtureData(initialContext);
            }

            // 4. Đăng ký AppDbContext sử dụng SQLite Connection đã mở
            services.AddDbContext<AppDbContext>(options =>
            {
                if (IndependentConnections) options.UseSqlite(connectionString);
                else options.UseSqlite(_sqliteConnection);
            });
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(GetTestSettings()));
        return base.CreateHost(builder);
    }

    protected virtual void PrepareFixtureData(AppDbContext db)
    {
        if (TestEnvironment is not ("Production" or "Staging")) return;

        // Mô phỏng roles được cấp trong bước chuẩn bị database, ngoài startup của Web API.
        foreach (var name in new[] { SeedConstants.AppRoles.Admin, SeedConstants.AppRoles.User })
            db.Roles.Add(new IdentityRole<Guid>(name) { Id = Guid.NewGuid(), NormalizedName = name.ToUpperInvariant() });

        db.SaveChanges();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _sqliteConnection?.Close();
            _sqliteConnection?.Dispose();
            _sqliteConnection = null;
        }
    }

    // The hosted key-ring warmup needs its own in-memory repository as well as the ephemeral protector.
    private sealed class FixtureKeyRepository : IXmlRepository
    {
        private readonly List<XElement> elements = [];

        public IReadOnlyCollection<XElement> GetAllElements()
        {
            lock (elements) return elements.Select(element => new XElement(element)).ToArray();
        }

        public void StoreElement(XElement element, string friendlyName)
        {
            lock (elements) elements.Add(new XElement(element));
        }
    }
}

