using System.Reflection;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.Infrastructure.Options;
using GameDistributionPlatform.Infrastructure.Services;
using GameDistributionPlatform.Infrastructure.Storage;
using GameDistributionPlatform.WebApi.Controllers;
using GameDistributionPlatform.WebApi.Exceptions;
using GameDistributionPlatform.WebApi.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

internal sealed record WalletSqlHostProfile(
    bool Enabled = true, bool RefreshIdentity = false, bool HasLimits = true, bool PublishedDemo = false,
    string Environment = "Testing", string AllowedServer = WalletSqlBaseline.Server,
    string AllowedCatalog = WalletSqlBaseline.Catalog, string ConnectionCatalog = WalletSqlBaseline.Catalog,
    string Migration = WalletSqlBaseline.Migration, bool Checkout = false, bool SingleStatement = false);

internal sealed class WalletSqlTestHost
{
    private static readonly Assembly WebApi = typeof(WalletFeatureGate).Assembly;
    internal static readonly Type DatabaseGuard = WebApi.GetType(
        "GameDistributionPlatform.WebApi.Hosting.SqlServerWalletDatabaseGuard", throwOnError: true)!;
    private static readonly Type HostSafety = WebApi.GetType(
        "GameDistributionPlatform.WebApi.Hosting.WalletHostSafety", throwOnError: true)!;
    private static readonly Func<IConfiguration, WalletOptions> ReadOptions = typeof(WalletFeatureGate)
        .GetMethod("ReadOptions", BindingFlags.NonPublic | BindingFlags.Static)!
        .CreateDelegate<Func<IConfiguration, WalletOptions>>();

    private readonly JwtOptions jwt = new()
    {
        Issuer = $"wallet-sql-fixture-{Guid.NewGuid():N}",
        Audience = $"wallet-sql-tests-{Guid.NewGuid():N}",
        SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ExpiryMinutes = 10
    };

    internal WebApplication Create(Guid runId, string gate, WalletSqlHostProfile profile,
        SqlServerWalletFixture.WalletSqlSessionGuard guard, WalletSqlFaults faults,
        IReadOnlyList<IInterceptor> additionalInterceptors)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = profile.Environment });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Wallet:Enabled"] = profile.Enabled.ToString(),
            ["Wallet:LimitsApproved"] = "true",
            ["Wallet:MinimumTopup"] = "10000",
            ["Wallet:MaximumTopup"] = "5000000",
            ["Wallet:MaximumCredit24Hours"] = "10000000",
            ["Wallet:MaximumBalance"] = profile.HasLimits ? "20000000" : null,
            ["Wallet:AllowedServer"] = profile.AllowedServer,
            ["Wallet:AllowedCatalog"] = profile.AllowedCatalog,
            ["Wallet:SchemaMigrationId"] = profile.Migration
        });

        var services = builder.Services;
        services.AddControllers().AddApplicationPart(typeof(WalletController).Assembly);
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = jwt.Issuer,
                ValidateAudience = true, ValidAudience = jwt.Audience,
                ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(jwt.GetSigningKeyBytes()),
                ValidateLifetime = true, RequireExpirationTime = true, RoleClaimType = "role", ClockSkew = TimeSpan.Zero
            };
            if (profile.RefreshIdentity)
                options.Events = new JwtBearerEvents { OnTokenValidated = ReloadIdentity };
        });
        services.AddAuthorization();
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>();

        var connection = new SqlConnectionStringBuilder(WalletSqlBaseline.ConnectionString(runId, gate: gate))
        {
            InitialCatalog = profile.ConnectionCatalog
        }.ConnectionString;
        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseSqlServer(connection, sql =>
            {
                sql.CommandTimeout(8);
                if (gate == "GateD" || profile.SingleStatement) sql.MaxBatchSize(1);
            });
            options.AddInterceptors(guard, faults.Writes, faults.Commit);
            options.AddInterceptors(additionalInterceptors);
        });
        var localEnvironment = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
        services.AddSingleton(HostSafety, Activator.CreateInstance(HostSafety, localEnvironment, profile.PublishedDemo, false)!);
        services.AddScoped<WalletOptions>(sp => ReadOptions(sp.GetRequiredService<IConfiguration>()));
        services.AddScoped(typeof(IWalletDatabaseGuard), DatabaseGuard);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<WalletMutationLimiter>();
        services.AddScoped<WalletFeatureGate>();
        services.AddScoped<WalletOperationService>();
        services.AddScoped<IWalletOperationReader>(sp => sp.GetRequiredService<WalletOperationService>());
        services.AddScoped<IWalletTopupService, WalletTopupService>();
        services.AddScoped<IWalletService, WalletService>();
        services.AddScoped<IWalletBalanceWriter, SqlServerWalletBalanceWriter>();
        if (profile.Checkout)
        {
            services.AddSingleton(new CheckoutAvailability(true));
            services.AddScoped<OrderService>();
            services.AddScoped<IOrderService>(sp => sp.GetRequiredService<OrderService>());
            services.AddScoped<IWalletCheckoutService, WalletCheckoutService>();
            services.AddScoped<IUserLibraryService, UserLibraryService>();
            services.AddScoped<IAdminReportingService, AdminReportingService>();
            services.AddScoped<IGameDownloadService, GameDownloadService>();
            services.AddSingleton<IGamePackageStorage>(new LocalGamePackageStorage(builder.Environment.ContentRootPath,
                new Dictionary<string, string>()));
        }

        // Compose only the in-memory HTTP pipeline. The production entry point and its seeder never run.
        var app = builder.Build();
        app.UseExceptionHandler();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        return app;
    }

    internal HttpClient Client(TestServer server, Guid? actor, bool admin = false, DelegatingHandler? interceptor = null,
        bool expired = false)
    {
        HttpClient client;
        if (interceptor is null) client = server.CreateClient();
        else
        {
            interceptor.InnerHandler = server.CreateHandler();
            client = new HttpClient(interceptor) { BaseAddress = server.BaseAddress };
        }
        client.Timeout = TimeSpan.FromSeconds(18);
        if (actor is Guid id)
        {
            var token = new JwtService(Options.Create(jwt)).GenerateToken(new()
            {
                Id = id, Email = "wallet-fixture@example.test", DisplayName = "Wallet SQL Fixture",
                Roles = [admin ? "Admin" : "User"]
            });
            client.DefaultRequestHeaders.Authorization = new("Bearer", expired ? ExpiredToken(id) : token.AccessToken);
        }
        return client;
    }

    private string ExpiredToken(Guid actor)
    {
        var now = DateTime.UtcNow;
        var handler = new JwtSecurityTokenHandler();
        return handler.CreateEncodedJwt(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, actor.ToString("D"))]),
            Issuer = jwt.Issuer, Audience = jwt.Audience, IssuedAt = now.AddHours(-2),
            NotBefore = now.AddHours(-2), Expires = now.AddHours(-1),
            SigningCredentials = new(new SymmetricSecurityKey(jwt.GetSigningKeyBytes()), SecurityAlgorithms.HmacSha256)
        });
    }

    private static async Task ReloadIdentity(TokenValidatedContext context)
    {
        var token = context.HttpContext.RequestAborted;
        if (context.Principal?.Identity is not ClaimsIdentity identity ||
            !Guid.TryParse(identity.FindFirst("sub")?.Value, out var userId))
        {
            context.Fail("Invalid test identity.");
            return;
        }

        token.ThrowIfCancellationRequested();
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var account = await users.FindByIdAsync(userId.ToString("D"));
        token.ThrowIfCancellationRequested();
        if (account is not { IsActive: true })
        {
            context.Fail("Inactive or missing test account.");
            return;
        }
        var roles = await users.GetRolesAsync(account);
        token.ThrowIfCancellationRequested();
        foreach (var claim in identity.FindAll("role").ToArray()) identity.RemoveClaim(claim);
        foreach (var role in roles) identity.AddClaim(new Claim("role", role));
    }
}
