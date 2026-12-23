using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using GameDistributionPlatform.Application.Auth;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Email;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.Infrastructure.Services;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Authentication;

public sealed class PasswordResetAndRememberMeTests : IDisposable
{
    private readonly PasswordResetFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Login_RememberMeTrueVsFalse_Returns14DayVs60MinuteExpiration()
    {
        var email = await SeedUserAsync("remember@example.test", "OldPass!123");
        using var client = _factory.CreateClient();

        using var shortResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "OldPass!123",
            rememberMe = false
        });
        Assert.Equal(HttpStatusCode.OK, shortResp.StatusCode);
        var shortAuth = (await shortResp.Content.ReadFromJsonAsync<AuthResponse>())!;
        var shortDuration = shortAuth.ExpiresAt - DateTimeOffset.UtcNow;
        Assert.InRange(shortDuration.TotalMinutes, 55, 65);

        using var longResp = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "OldPass!123",
            rememberMe = true
        });
        Assert.Equal(HttpStatusCode.OK, longResp.StatusCode);
        var longAuth = (await longResp.Content.ReadFromJsonAsync<AuthResponse>())!;
        var longDuration = longAuth.ExpiresAt - DateTimeOffset.UtcNow;
        Assert.InRange(longDuration.TotalDays, 13.9, 14.1);
    }

    [Fact]
    public async Task ForgotPassword_IsAntiEnumeration_AndHashesOtpWithoutStoringPlainText()
    {
        var email = await SeedUserAsync("otp-user@example.test", "OldPass!123");
        using var client = _factory.CreateClient();

        // Unknown email still returns 200 OK with exact neutral message and sends 0 emails
        using var unknownResp = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "ghost@example.test" });
        Assert.Equal(HttpStatusCode.OK, unknownResp.StatusCode);
        var unknownBody = (await unknownResp.Content.ReadFromJsonAsync<PasswordResetMessageResponse>())!;
        Assert.Equal(PasswordResetService.NeutralForgotResponse, unknownBody.Message);
        Assert.Empty(_factory.EmailSender.Sent);

        // Existing user returns exact same neutral message, sends 1 email with 6-digit OTP, and stores hash only
        using var knownResp = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "OTP-USER@EXAMPLE.TEST" });
        Assert.Equal(HttpStatusCode.OK, knownResp.StatusCode);
        var knownBody = (await knownResp.Content.ReadFromJsonAsync<PasswordResetMessageResponse>())!;
        Assert.Equal(PasswordResetService.NeutralForgotResponse, knownBody.Message);

        var sent = Assert.Single(_factory.EmailSender.Sent);
        var otp = ExtractOtp(sent);
        Assert.Matches(@"^\d{6}$", otp);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.PasswordResetOtps.AsNoTracking().SingleAsync();
        Assert.Equal(email, saved.Email);
        Assert.NotEqual(otp, saved.OtpHash);
        Assert.DoesNotContain(otp, saved.OtpHash, StringComparison.Ordinal);
        Assert.Equal(0, saved.AttemptCount);
        Assert.Null(saved.UsedAt);
    }

    [Fact]
    public async Task ForgotPassword_EnforcesCooldown_AndInvalidatesOldOtpWhenResentAfterCooldown()
    {
        var email = await SeedUserAsync("cooldown@example.test", "OldPass!123");
        using var client = _factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        Assert.Single(_factory.EmailSender.Sent);
        var firstOtp = ExtractOtp(_factory.EmailSender.Sent.First());

        // Immediate second request within 60s cooldown must NOT send a duplicate email
        _factory.Clock.Advance(TimeSpan.FromSeconds(30));
        using var duringCooldown = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        Assert.Equal(HttpStatusCode.OK, duringCooldown.StatusCode);
        Assert.Single(_factory.EmailSender.Sent);

        // After 60s cooldown, a new OTP is sent and the first OTP is invalidated
        _factory.Clock.Advance(TimeSpan.FromSeconds(31));
        using var afterCooldown = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        Assert.Equal(HttpStatusCode.OK, afterCooldown.StatusCode);
        Assert.Equal(2, _factory.EmailSender.Sent.Count);

        using var oldOtpAttempt = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            otp = firstOtp,
            newPassword = "NewStrong!456"
        });
        Assert.Equal(HttpStatusCode.BadRequest, oldOtpAttempt.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_WrongOtpIncrementsAttempts_AndLocksOutAfter5Failures()
    {
        var email = await SeedUserAsync("lockout@example.test", "OldPass!123");
        using var client = _factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        var realOtp = ExtractOtp(_factory.EmailSender.Sent.First());
        var wrongOtp = realOtp == "000000" ? "111111" : "000000";

        for (var i = 1; i <= 5; i++)
        {
            using var attempt = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
            {
                email,
                otp = wrongOtp,
                newPassword = "NewStrong!456"
            });
            Assert.Equal(HttpStatusCode.BadRequest, attempt.StatusCode);
        }

        // Even the real OTP is now invalidated after 5 failed attempts
        using var afterLockout = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            otp = realOtp,
            newPassword = "NewStrong!456"
        });
        Assert.Equal(HttpStatusCode.BadRequest, afterLockout.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.PasswordResetOtps.AsNoTracking().SingleAsync();
        Assert.Equal(5, row.AttemptCount);
        Assert.NotNull(row.UsedAt);
    }

    [Fact]
    public async Task ResetPassword_RejectsExpiredOtp()
    {
        var email = await SeedUserAsync("expired@example.test", "OldPass!123");
        using var client = _factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        var otp = ExtractOtp(_factory.EmailSender.Sent.First());

        _factory.Clock.Advance(TimeSpan.FromMinutes(11));

        using var expiredResp = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            otp,
            newPassword = "NewStrong!456"
        });
        Assert.Equal(HttpStatusCode.BadRequest, expiredResp.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_Success_UpdatesPassword_RejectsOldPassword_AndPreventsOtpReuse()
    {
        var email = await SeedUserAsync("success-reset@example.test", "OldPass!123");
        using var client = _factory.CreateClient();

        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email });
        var otp = ExtractOtp(_factory.EmailSender.Sent.First());

        // Weak password rejected before consuming OTP
        using var weakResp = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            otp,
            newPassword = "weakpassword"
        });
        Assert.Equal(HttpStatusCode.BadRequest, weakResp.StatusCode);

        // Valid OTP + strong new password succeeds
        using var resetResp = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            otp,
            newPassword = "NewStrong!456"
        });
        Assert.Equal(HttpStatusCode.OK, resetResp.StatusCode);

        // Old password no longer works
        using var oldLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "OldPass!123" });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        // New password works
        using var newLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "NewStrong!456" });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);

        // Reusing the same OTP must fail
        using var reuseResp = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            otp,
            newPassword = "AnotherStrong!789"
        });
        Assert.Equal(HttpStatusCode.BadRequest, reuseResp.StatusCode);
    }

    private static string ExtractOtp(EmailMessage email)
    {
        var match = Regex.Match(email.PlainTextBody ?? email.HtmlBody, @"\b(\d{6})\b");
        Assert.True(match.Success, "OTP 6 digits not found in sent email.");
        return match.Groups[1].Value;
    }

    private async Task<string> SeedUserAsync(string email, string password)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = "Reset Tester",
            IsActive = true,
            EmailConfirmed = true,
        };
        var created = await userManager.CreateAsync(user, password);
        Assert.True(created.Succeeded);
        await userManager.AddToRoleAsync(user, "User");
        return email.ToLowerInvariant();
    }

    private sealed class PasswordResetFactory : CustomWebApplicationFactory
    {
        public RecordingEmailSender EmailSender { get; } = new();
        public AdjustableTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero));

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(EmailSender);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
            });
        }
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailMessage> Sent { get; } = new();

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Sent.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }
}

