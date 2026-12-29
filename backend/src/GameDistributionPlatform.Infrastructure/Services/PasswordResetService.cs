using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GameDistributionPlatform.Application.Auth;
using GameDistributionPlatform.Application.Email;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.Infrastructure.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class PasswordResetService(
    UserManager<ApplicationUser> userManager,
    AppDbContext db,
    IEmailSender emailSender,
    IOptions<JwtOptions> jwtOptionsAccessor,
    TimeProvider clock) : IPasswordResetService
{
    public const string NeutralForgotResponse =
        "Nếu email tồn tại trong hệ thống, mã OTP đặt lại mật khẩu đã được gửi.";

    public const string UniformInvalidOtpMessage =
        "Mã OTP không hợp lệ hoặc đã hết hạn. Vui lòng kiểm tra lại hoặc yêu cầu mã mới.";

    private const int OtpExpiryMinutes = 10;
    private const int ResendCooldownSeconds = 60;
    private const int MaxAttempts = 5;

    public async Task<PasswordResetMessageResponse> RequestOtpAsync(
        ForgotPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var user = await userManager.FindByEmailAsync(normalizedEmail);
        if (user is null || !user.IsActive)
        {
            return new PasswordResetMessageResponse(NeutralForgotResponse);
        }

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var recentOtp = await db.PasswordResetOtps.AsNoTracking()
            .Where(row => row.UserId == user.Id)
            .OrderByDescending(row => row.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (recentOtp is not null && (nowUtc - recentOtp.CreatedAt).TotalSeconds < ResendCooldownSeconds)
        {
            // Chống spam nhưng vẫn giữ phản hồi trung tính để không lộ trạng thái email.
            return new PasswordResetMessageResponse(NeutralForgotResponse);
        }

        var activeOtps = await db.PasswordResetOtps
            .Where(row => row.UserId == user.Id && row.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var previous in activeOtps)
        {
            previous.UsedAt = nowUtc;
        }

        var otpId = Guid.NewGuid();
        var plainOtp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var otpHash = ComputeOtpHash(otpId, normalizedEmail, plainOtp);

        var otpEntity = new PasswordResetOtp
        {
            Id = otpId,
            UserId = user.Id,
            Email = normalizedEmail,
            OtpHash = otpHash,
            ExpiresAt = nowUtc.AddMinutes(OtpExpiryMinutes),
            AttemptCount = 0,
            UsedAt = null,
            CreatedAt = nowUtc,
        };

        db.PasswordResetOtps.Add(otpEntity);
        await db.SaveChangesAsync(cancellationToken);

        var emailMessage = BuildOtpEmail(user.Email ?? normalizedEmail, user.DisplayName, plainOtp);
        await emailSender.SendAsync(emailMessage, cancellationToken);

        return new PasswordResetMessageResponse(NeutralForgotResponse);
    }

    public async Task<PasswordResetMessageResponse> ResetPasswordAsync(
        ResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidatePasswordStrength(request.NewPassword);

        var normalizedEmail = NormalizeEmail(request.Email);
        var trimmedOtp = request.Otp.Trim();
        var nowUtc = clock.GetUtcNow().UtcDateTime;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var otpEntity = await db.PasswordResetOtps
            .Where(row => row.Email == normalizedEmail && row.UsedAt == null)
            .OrderByDescending(row => row.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (otpEntity is null || otpEntity.ExpiresAt <= nowUtc)
        {
            throw new BadRequestException(UniformInvalidOtpMessage);
        }

        if (otpEntity.AttemptCount >= MaxAttempts)
        {
            otpEntity.UsedAt = nowUtc;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw new BadRequestException(UniformInvalidOtpMessage);
        }

        var candidateHash = ComputeOtpHash(otpEntity.Id, normalizedEmail, trimmedOtp);
        if (!HashesMatch(otpEntity.OtpHash, candidateHash))
        {
            otpEntity.AttemptCount++;
            if (otpEntity.AttemptCount >= MaxAttempts)
            {
                otpEntity.UsedAt = nowUtc;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw new BadRequestException(UniformInvalidOtpMessage);
        }

        var user = await userManager.FindByIdAsync(otpEntity.UserId.ToString());
        if (user is null || !user.IsActive)
        {
            throw new BadRequestException(UniformInvalidOtpMessage);
        }

        foreach (var validator in userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(userManager, user, request.NewPassword);
            if (!result.Succeeded)
            {
                throw new BadRequestException("Mật khẩu mới phải có ít nhất 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt.");
            }
        }

        user.PasswordHash = userManager.PasswordHasher.HashPassword(user, request.NewPassword);
        user.SecurityStamp = Guid.NewGuid().ToString();
        var updateResult = await userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new InternalServerException("Không thể cập nhật mật khẩu mới. Vui lòng thử lại.");
        }

        otpEntity.UsedAt = nowUtc;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PasswordResetMessageResponse("Đặt lại mật khẩu thành công. Bạn có thể đăng nhập bằng mật khẩu mới.");
    }

    private string ComputeOtpHash(Guid otpId, string normalizedEmail, string plainOtp)
    {
        var keyBytes = jwtOptionsAccessor.Value.GetSigningKeyBytes();
        var payload = Encoding.UTF8.GetBytes($"pwd-reset:{otpId:N}:{normalizedEmail}:{plainOtp}");
        using var hmac = new HMACSHA256(keyBytes);
        return Convert.ToHexStringLower(hmac.ComputeHash(payload));
    }

    private static bool HashesMatch(string expectedHex, string candidateHex)
    {
        try
        {
            var expectedBytes = Convert.FromHexString(expectedHex);
            var candidateBytes = Convert.FromHexString(candidateHex);
            return expectedBytes.Length == candidateBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(expectedBytes, candidateBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void ValidatePasswordStrength(string password)
    {
        if (string.IsNullOrEmpty(password) ||
            password.Length < 8 ||
            !password.Any(char.IsUpper) ||
            !password.Any(char.IsLower) ||
            !password.Any(char.IsDigit) ||
            !password.Any(ch => !char.IsLetterOrDigit(ch)))
        {
            throw new BadRequestException("Mật khẩu mới phải có ít nhất 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt.");
        }
    }

    private static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();

    private static EmailMessage BuildOtpEmail(string toEmail, string displayName, string otp)
    {
        var safeName = string.IsNullOrWhiteSpace(displayName) ? "bạn" : System.Net.WebUtility.HtmlEncode(displayName);
        var subject = "[GameVault] Mã OTP đặt lại mật khẩu";
        var plainText =
            $"Xin chào {displayName},\n\n" +
            $"Mã OTP đặt lại mật khẩu GameVault của bạn là: {otp}\n" +
            $"Mã có hiệu lực trong {OtpExpiryMinutes} phút và chỉ sử dụng được một lần.\n\n" +
            "Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này.";

        var html = $"""
            <div style="font-family:'Segoe UI',Arial,sans-serif;background:#0b0e17;color:#f2f6ff;padding:28px;border-radius:12px;max-width:520px;margin:0 auto;">
              <div style="font-size:18px;font-weight:800;letter-spacing:0.04em;color:#8b70ff;margin-bottom:16px;">GAMEVAULT</div>
              <h2 style="margin:0 0 12px;font-size:20px;color:#f2f6ff;">Yêu cầu đặt lại mật khẩu</h2>
              <p style="margin:0 0 16px;color:#b8c6e0;line-height:1.55;">Xin chào <strong>{safeName}</strong>, sử dụng mã OTP 6 chữ số bên dưới để đặt lại mật khẩu tài khoản GameVault của bạn:</p>
              <div style="background:#121c30;border:1px solid #26cede;border-radius:10px;padding:18px;text-align:center;margin:18px 0;">
                <span style="font-size:32px;font-weight:800;letter-spacing:0.32em;color:#26cede;">{otp}</span>
              </div>
              <p style="margin:0 0 10px;color:#94a5c3;font-size:13px;">Mã OTP có hiệu lực trong <strong>{OtpExpiryMinutes} phút</strong> và tối đa <strong>{MaxAttempts} lần nhập</strong>.</p>
              <p style="margin:0;color:#94a5c3;font-size:13px;">Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email này để giữ an toàn cho tài khoản.</p>
            </div>
            """;

        return new EmailMessage(toEmail, subject, html, plainText);
    }
}

