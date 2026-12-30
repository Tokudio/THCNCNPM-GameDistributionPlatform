using System.IdentityModel.Tokens.Jwt;
using System.Runtime.ExceptionServices;
using System.Security.Claims;
using System.Security.Cryptography;
using GameDistributionPlatform.Application.Auth;
using GameDistributionPlatform.Application.Email;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Application.Payments;
using GameDistributionPlatform.Application.Refunds;
using GameDistributionPlatform.Application.Support;
using GameDistributionPlatform.Application.Wallet;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Data.Wallets;
using GameDistributionPlatform.Infrastructure.Email;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.Infrastructure.Options;
using GameDistributionPlatform.Infrastructure.Payments;
using GameDistributionPlatform.Infrastructure.Refunds;
using GameDistributionPlatform.Infrastructure.Services;
using GameDistributionPlatform.Infrastructure.Storage;
using GameDistributionPlatform.Infrastructure.Support;
using GameDistributionPlatform.WebApi.Exceptions;
using GameDistributionPlatform.WebApi.Hosting;
using GameDistributionPlatform.WebApi.Hubs;
using GameDistributionPlatform.WebApi.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var isLocalEnvironment = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
var forwarding = DeploymentSecurity.ReadForwardedHeaders(builder.Configuration);
var localDemo = LocalDemoHosting.Configure(builder, forwarding is not null);
var localMain = LocalMainHosting.Configure(builder, localDemo is not null, forwarding is not null);
var localMainWallet = LocalMainWalletHosting.Configure(builder, localDemo is not null, forwarding is not null);
var useLocalMain = localMain || localMainWallet;
var demoInstantTopup = localMainWallet && builder.Configuration.GetValue<bool>("Wallet:DemoInstantTopup");
if (useLocalMain && string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
    builder.Configuration["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var verifyOnly = localDemo?.VerifyOnly == true;
var useHsts = !isLocalEnvironment && builder.Configuration.GetValue("HttpSecurity:HstsEnabled", false);

if (!isLocalEnvironment)
{
    var allowedHosts = DeploymentSecurity.ValidateConfiguration(builder.Configuration);
    builder.Services.PostConfigure<HostFilteringOptions>(options =>
    {
        options.AllowedHosts = allowedHosts;
        options.AllowEmptyHosts = false;
        options.IncludeFailureMessage = false;
    });

    // Lỗi request được ghi một lần tại GlobalExceptionHandler, với traceId và loại lỗi đã lọc.
    builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);
    builder.Logging.AddFilter(typeof(JwtBearerHandler).FullName, LogLevel.None);
}

// Add services to the container and configure model validation response
builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problemDetails = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
            Instance = context.HttpContext.Request.Path,
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
        };

        problemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        if (context.ActionDescriptor.EndpointMetadata.OfType<ServiceFilterAttribute>()
            .Any(filter => filter.ServiceType == typeof(WalletFeatureGate)))
            problemDetails.Extensions["code"] = "wallet_validation_failed";

        var result = new BadRequestObjectResult(problemDetails);
        result.ContentTypes.Add("application/problem+json");

        return result;
    };
});

// Configure ProblemDetails and GlobalExceptionHandler
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
var dataProtectionKeysDirectory = builder.Configuration["DataProtection:KeysDirectory"];
if (!string.IsNullOrWhiteSpace(dataProtectionKeysDirectory))
{
    var resolvedKeysDir = Path.IsPathRooted(dataProtectionKeysDirectory)
        ? dataProtectionKeysDirectory
        : Path.Combine(builder.Environment.ContentRootPath, dataProtectionKeysDirectory);
    Directory.CreateDirectory(resolvedKeysDir);
    builder.Services.AddDataProtection()
        .SetApplicationName("GameDistributionPlatform")
        .PersistKeysToFileSystem(new DirectoryInfo(resolvedKeysDir));
}
builder.Services.AddAuthRateLimiting(builder.Configuration);
builder.Services.AddAiAssistant(builder.Configuration);
builder.Services.AddSignalR();
var allowedCorsOrigins = DeploymentSecurity.ReadCorsOrigins(builder.Configuration, isLocalEnvironment);
if (allowedCorsOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("SupportFrontend", policy =>
        {
            policy.WithOrigins(allowedCorsOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    });
}

// Configure DbContext with SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(localDemo is null
        ? builder.Configuration.GetConnectionString("DefaultConnection")
        : localDemo.ConnectionString));
builder.Services.AddHealthProbes(verifyOnly);

// Configure ASP.NET Core Identity Core for ApplicationUser & IdentityRole<Guid>
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.User.RequireUniqueEmail = true;
})
.AddRoles<IdentityRole<Guid>>()
.AddEntityFrameworkStores<AppDbContext>();

// Configure JWT Options and ValidationOnStart
builder.Services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateOnStart();

// Register Application & Infrastructure Services
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.AddSingleton(new EmailEnvironmentSafety(isLocalEnvironment));
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IGameService, GameService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<INotificationService>(services => services.GetRequiredService<NotificationService>());
builder.Services.AddSingleton<SignalRSupportChatNotifier>();
builder.Services.AddSingleton<ISupportChatNotifier>(services => services.GetRequiredService<SignalRSupportChatNotifier>());
builder.Services.AddSingleton<IAdminNotificationBroadcaster>(services => services.GetRequiredService<SignalRSupportChatNotifier>());
builder.Services.AddSingleton<IAdminNotificationDispatcher, AdminNotificationDispatcher>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<IOrderService>(services => services.GetRequiredService<OrderService>());
builder.Services.Configure<VnPayOptions>(builder.Configuration.GetSection(VnPayOptions.SectionName));
builder.Services.AddScoped<IVnPayService, VnPayService>();
builder.Services.AddScoped<IWalletCheckoutService, WalletCheckoutService>();
builder.Services.AddScoped<IUserLibraryService, UserLibraryService>();
builder.Services.AddScoped<IUserWishlistService, UserWishlistService>();
builder.Services.AddScoped(_ => WalletFeatureGate.ReadOptions(builder.Configuration));
builder.Services.AddSingleton(new WalletHostSafety(isLocalEnvironment, localDemo is not null, localMainWallet)
{
    DemoInstantTopup = demoInstantTopup,
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<WalletMutationLimiter>();
builder.Services.AddScoped<IWalletDatabaseGuard, SqlServerWalletDatabaseGuard>();
builder.Services.AddScoped<WalletFeatureGate>();
builder.Services.AddScoped<IWalletService, WalletService>();
builder.Services.AddScoped<IWalletTopupService, WalletTopupService>();
builder.Services.AddScoped<IWalletVnPayTopupService, WalletVnPayTopupService>();
builder.Services.AddScoped<IWalletBalanceWriter, SqlServerWalletBalanceWriter>();
builder.Services.AddScoped<WalletOperationService>();
builder.Services.AddScoped<IWalletOperationReader>(services => services.GetRequiredService<WalletOperationService>());
builder.Services.AddScoped<IGameDownloadService, GameDownloadService>();
var demoPackages = isLocalEnvironment && !verifyOnly
    ? builder.Configuration.GetSection("GameDownloads:Packages").GetChildren()
        .ToDictionary(entry => entry.Key, entry => entry.Value ?? string.Empty)
    : new Dictionary<string, string>();
builder.Services.AddSingleton<IGamePackageStorage>(services =>
    new LocalGamePackageStorage(
        builder.Environment.ContentRootPath,
        demoPackages,
        services.GetRequiredService<IConfiguration>()["GameDownloads:PackagesDirectory"]));
builder.Services.AddScoped<IAdminReportingService, AdminReportingService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<ISupportChatService, SupportChatService>();
builder.Services.AddScoped<IRefundService, RefundService>();
builder.Services.AddSingleton(new CheckoutAvailability(isLocalEnvironment && !verifyOnly));

// Configure JWT Authentication
var jwtConfig = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException($"Configuration section '{JwtOptions.SectionName}' is missing.");
var signingKeyBytes = jwtConfig.GetSigningKeyBytes();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.SaveToken = false;
    options.IncludeErrorDetails = false;
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtConfig.Issuer,
        ValidateAudience = true,
        ValidAudience = jwtConfig.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(signingKeyBytes),
        ValidateLifetime = true,
        RequireExpirationTime = true,
        ClockSkew = TimeSpan.Zero,
        NameClaimType = "name",
        RoleClaimType = "role"
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments(SupportChatHub.Route))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            if (verifyOnly)
            {
                context.Fail("Accounts are unavailable in artifact verification mode.");
                return;
            }

            var userIdString = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (string.IsNullOrWhiteSpace(userIdString) || !Guid.TryParse(userIdString, out var userId))
            {
                context.Fail("Missing or invalid 'sub' claim.");
                return;
            }

            context.HttpContext.RequestAborted.ThrowIfCancellationRequested();

            var services = context.HttpContext.RequestServices;

            try
            {
                var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(userId.ToString());
                context.HttpContext.RequestAborted.ThrowIfCancellationRequested();

                if (user == null || !user.IsActive)
                {
                    context.Fail("User account is inactive or not found.");
                    return;
                }

                var roles = await userManager.GetRolesAsync(user);
                context.HttpContext.RequestAborted.ThrowIfCancellationRequested();

                if (context.Principal?.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
                {
                    throw new InvalidOperationException("The validated JWT principal does not contain an authenticated identity.");
                }

                foreach (var roleClaim in identity.FindAll("role").ToArray())
                {
                    identity.RemoveClaim(roleClaim);
                }

                foreach (var role in roles)
                {
                    if (!string.IsNullOrWhiteSpace(role))
                    {
                        identity.AddClaim(new Claim("role", role));
                    }
                }
            }
            catch (OperationCanceledException) when (context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new JwtUserLookupException(ex);
            }
        },
        OnAuthenticationFailed = context =>
        {
            if (context.Exception is JwtUserLookupException)
            {
                ExceptionDispatchInfo.Capture(context.Exception).Throw();
            }

            if (context.Exception is OperationCanceledException && context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                ExceptionDispatchInfo.Capture(context.Exception).Throw();
            }

            return Task.CompletedTask;
        },
        OnChallenge = async context =>
        {
            if (context.AuthenticateFailure is JwtUserLookupException)
            {
                ExceptionDispatchInfo.Capture(context.AuthenticateFailure).Throw();
            }

            if (context.Response.HasStarted || context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                return;
            }

            context.HandleResponse();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers["WWW-Authenticate"] = JwtBearerDefaults.AuthenticationScheme;

            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Authentication is required to access this resource. Please provide a valid Bearer token.",
                Instance = context.Request.Path,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2"
            };
            problemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

            var problemDetailsService = context.HttpContext.RequestServices.GetService<IProblemDetailsService>();
            var written = false;

            if (problemDetailsService != null)
            {
                written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = problemDetails
                });
            }

            if (!written)
            {
                await context.Response.WriteAsJsonAsync(
                    problemDetails,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: context.HttpContext.RequestAborted);
            }
        },
        OnForbidden = async context =>
        {
            if (context.Response.HasStarted || context.HttpContext.RequestAborted.IsCancellationRequested)
            {
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;

            var problemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = "You do not have permission to access this resource.",
                Instance = context.Request.Path,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4"
            };
            problemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;

            var problemDetailsService = context.HttpContext.RequestServices.GetService<IProblemDetailsService>();
            var written = false;

            if (problemDetailsService != null)
            {
                written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = problemDetails
                });
            }

            if (!written)
            {
                await context.Response.WriteAsJsonAsync(
                    problemDetails,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: context.HttpContext.RequestAborted);
            }
        }
    };
});

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[JwtBearerDefaults.AuthenticationScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Nhập JWT AccessToken nhận được từ Login API."
        };

        return Task.CompletedTask;
    });

    options.AddOperationTransformer((operation, context, _) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.Any(item => item is IAllowAnonymous) || !metadata.Any(item => item is IAuthorizeData))
        {
            return Task.CompletedTask;
        }

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, context.Document)] = []
        });

        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Validate JWT configuration before executing Database Seeding
var jwtValidator = new JwtOptionsValidator();
var validationResult = jwtValidator.Validate(null, jwtConfig);
if (validationResult.Failed)
{
    throw new OptionsValidationException(
        JwtOptions.SectionName,
        typeof(JwtOptions),
        validationResult.Failures);
}

// Seed và bootstrap tự động chỉ dành cho môi trường phát triển và kiểm thử biệt lập.
if (localMain)
{
    using var startupDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
    await LocalMainHosting.VerifyDatabaseAsync(builder.Configuration, startupDeadline.Token);
}
else if (localMainWallet)
{
    using var startupDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
    await LocalMainWalletHosting.VerifyDatabaseAsync(app.Services, builder.Configuration, startupDeadline.Token);
}
else if (localDemo is { VerifyOnly: false })
{
    await using var scope = app.Services.CreateAsyncScope();
    await localDemo.VerifyDatabaseAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}
else if (isLocalEnvironment && localDemo is null)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        await DatabaseSeeder.SeedAsync(services, builder.Configuration);
    }
    catch (Exception ex)
    {
        logger.LogCritical(ex, "A critical error occurred during database seeding.");
        throw; // Fail-fast policy: Do not silently continue if seeding fails
    }
}
else if (!isLocalEnvironment && localDemo is null)
{
    var autoMigrate = builder.Configuration.GetValue("Database:AutoMigrateOnStartup", false);
    var seedDefaults = builder.Configuration.GetValue("Database:SeedRolesAndDefaultData", false);
    var allowProdAdmin = builder.Configuration.GetValue("Database:AllowProductionBootstrapAdmin", false);

    if (autoMigrate || seedDefaults)
    {
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILogger<Program>>();
        try
        {
            if (autoMigrate)
            {
                var db = services.GetRequiredService<AppDbContext>();
                if (db.Database.IsSqlServer())
                {
                    logger.LogInformation("Applying pending EF Core migrations on startup...");
                    await db.Database.MigrateAsync();
                }
            }

            if (seedDefaults)
            {
                await DatabaseSeeder.SeedProductionAsync(services, builder.Configuration, allowProdAdmin);
            }
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "A critical error occurred during opt-in production database initialization.");
            throw;
        }
    }
}

// Configure the HTTP request pipeline.
if (forwarding is not null)
{
    // Không xử lý forwarded headers khi máy chủ không cung cấp địa chỉ của peer.
    app.UseWhen(context => context.Connection.RemoteIpAddress is not null, branch => branch.UseForwardedHeaders(forwarding));
}

app.UseApiResponseSecurity();
app.UseExceptionHandler();

if (useLocalMain)
{
    app.Use(async (context, next) =>
    {
        if (!LocalMainHosting.IsLoopbackRequest(context))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next(context);
    });
}

// Configure OpenAPI and Swagger UI
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "GameDistributionPlatform API v1");

        options.RoutePrefix = "swagger";
        options.DocumentTitle = "GameDistributionPlatform API";
    });
}

if (useHsts)
    app.UseHsts();

if (!useLocalMain)
{
    app.UseWhen(
        context => !DeploymentSecurity.IsLoopbackHealthProbe(context),
        branch => branch.UseHttpsRedirection());
}
if (!isLocalEnvironment)
{
    // Nếu HTTPS redirect chưa có đích, vẫn từ chối HTTP trước khi vào API (trừ Docker loopback health probe).
    app.Use(async (context, next) =>
    {
        if (context.Request.IsHttps || DeploymentSecurity.IsLoopbackHealthProbe(context))
        {
            await next(context);
            return;
        }

        await Results.Problem(
            title: "HTTPS Required",
            statusCode: StatusCodes.Status400BadRequest,
            instance: context.Request.Path,
            extensions: new Dictionary<string, object?> { ["traceId"] = context.TraceIdentifier }).ExecuteAsync(context);
    });
}

if (localDemo is not null)
    LocalDemoHosting.UseAngularFiles(app);

// Phục vụ ảnh trò chơi đã tải lên từ wwwroot/uploads với danh sách MIME an toàn.
var uploadsRoot = Path.Combine(
    string.IsNullOrWhiteSpace(app.Environment.WebRootPath)
        ? Path.Combine(app.Environment.ContentRootPath, "wwwroot")
        : app.Environment.WebRootPath,
    "uploads");
Directory.CreateDirectory(uploadsRoot);
var uploadsProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot);
app.Lifetime.ApplicationStopped.Register(uploadsProvider.Dispose);
var uploadContentTypes = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
uploadContentTypes.Mappings.Clear();
uploadContentTypes.Mappings[".jpg"] = "image/jpeg";
uploadContentTypes.Mappings[".jpeg"] = "image/jpeg";
uploadContentTypes.Mappings[".png"] = "image/png";
uploadContentTypes.Mappings[".webp"] = "image/webp";
app.UseStaticFiles(new StaticFileOptions
{
    RequestPath = "/uploads",
    FileProvider = uploadsProvider,
    ContentTypeProvider = uploadContentTypes,
    OnPrepareResponse = context =>
    {
        context.Context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Context.Response.Headers.CacheControl = "public,max-age=86400";
    }
});

app.UseRouting();
if (allowedCorsOrigins.Length > 0)
{
    app.UseCors("SupportFrontend");
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (verifyOnly)
{
    // Giữ challenge và route matching thật. Chặn controller cần DB trong chế độ kiểm tra artifact.
    app.Use(async (context, next) =>
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null &&
            context.Request.Path.StartsWithSegments("/api"))
        {
            await Results.Problem(
                title: "Demo database unavailable in artifact verification mode.",
                statusCode: StatusCodes.Status503ServiceUnavailable).ExecuteAsync(context);
            return;
        }

        await next(context);
    });
}

app.MapControllers();
app.MapHub<SupportChatHub>(SupportChatHub.Route);
app.MapHealthProbes();

app.Run();

public partial class Program { }
