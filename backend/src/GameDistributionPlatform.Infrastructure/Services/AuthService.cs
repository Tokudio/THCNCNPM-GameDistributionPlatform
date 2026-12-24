using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _dbContext;
    private readonly IJwtService _jwtService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        AppDbContext dbContext,
        IJwtService jwtService,
        ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _jwtService = jwtService;
        _logger = logger;
    }

    public async Task<UserInfoResponse> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra Email trước khi mở Transaction
        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
        {
            throw new ConflictException("Email is already registered.");
        }

        // 2. Mở Database Transaction
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var isRolledBack = false;

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            DisplayName = request.DisplayName.Trim(),
            IsActive = true,
            EmailConfirmed = false,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            // 3. Tạo User qua UserManager
            var createResult = await _userManager.CreateAsync(user, request.Password);
            if (!createResult.Succeeded)
            {
                await SafeRollbackAsync(transaction);
                isRolledBack = true;

                if (createResult.Errors.Any(e => e.Code == "DuplicateEmail" || e.Code == "DuplicateUserName"))
                {
                    throw new ConflictException("Email is already registered.");
                }

                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new BadRequestException($"User creation failed: {errors}");
            }

            // 4. Gán Role User mặc định
            var roleResult = await _userManager.AddToRoleAsync(user, SeedConstants.AppRoles.User);
            if (!roleResult.Succeeded)
            {
                await SafeRollbackAsync(transaction);
                isRolledBack = true;

                _logger.LogCritical("Failed to assign 'User' role to user {UserId}.", user.Id);
                throw new InternalServerException("User created but role assignment failed.");
            }

            // 5. Commit Transaction khi cả hai thao tác thành công
            await transaction.CommitAsync(cancellationToken);

            return new UserInfoResponse
            {
                Id = user.Id,
                Email = user.Email!,
                DisplayName = user.DisplayName,
                Roles = new[] { SeedConstants.AppRoles.User }
            };
        }
        catch (DbUpdateException ex)
        {
            if (!isRolledBack)
            {
                await SafeRollbackAsync(transaction);
                isRolledBack = true;
            }

            // Xử lý vi phạm Unique Constraint từ SQL Server (Error 2601 hoặc 2627)
            if (FindSqlException(ex) is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                // Sau khi Rollback, kiểm tra lại Email có thực sự tồn tại trong Database hay không
                var duplicateCheck = await _userManager.FindByEmailAsync(request.Email);
                if (duplicateCheck != null)
                {
                    throw new ConflictException("Email is already registered.");
                }
            }

            // Giữ ngoại lệ gốc để API ghi nhận lỗi một lần cùng traceId.
            throw;
        }
        catch (Exception)
        {
            if (!isRolledBack)
            {
                await SafeRollbackAsync(transaction);
                isRolledBack = true;
            }

            throw;
        }
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user == null || !await _userManager.CheckPasswordAsync(user, request.Password) || !user.IsActive)
        {
            // Không ghi Password, JWT hoặc Email người dùng vào log.
            _logger.LogWarning("Authentication failed for login request.");
            throw new UnauthorizedException("Invalid email or password.");
        }

        var roles = await _userManager.GetRolesAsync(user);

        var userInfo = new UserInfoResponse
        {
            Id = user.Id,
            Email = user.Email!,
            DisplayName = user.DisplayName,
            Roles = roles.ToList()
        };

        return request.RememberMe
            ? _jwtService.GenerateToken(userInfo, rememberMe: true)
            : _jwtService.GenerateToken(userInfo);
    }

    public async Task<UserInfoResponse?> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await _userManager.FindByIdAsync(userId.ToString());
        cancellationToken.ThrowIfCancellationRequested();

        if (user == null || !user.IsActive)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);

        return new UserInfoResponse
        {
            Id = user.Id,
            Email = user.Email!,
            DisplayName = user.DisplayName,
            Roles = roles.ToList()
        };
    }

    public async Task<ProfileSessionResponse> UpdateProfileAsync(
        Guid userId,
        UpdateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var displayName = request.DisplayName?.Trim() ?? string.Empty;
        if (displayName.Length is < 2 or > 50)
        {
            throw new BadRequestException("Tên hiển thị phải từ 2 đến 50 ký tự.");
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        cancellationToken.ThrowIfCancellationRequested();
        if (user == null || !user.IsActive)
        {
            throw new UnauthorizedException("Tài khoản không tồn tại hoặc đã bị tạm khóa.");
        }

        user.DisplayName = displayName;
        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new BadRequestException("Không thể cập nhật tên hiển thị lúc này. Vui lòng thử lại.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        var userInfo = new UserInfoResponse
        {
            Id = user.Id,
            Email = user.Email!,
            DisplayName = user.DisplayName,
            Roles = roles.ToList()
        };

        var token = request.RememberMe
            ? _jwtService.GenerateToken(userInfo, rememberMe: true)
            : _jwtService.GenerateToken(userInfo);

        return new ProfileSessionResponse(userInfo, token, "Cập nhật tên hiển thị thành công.");
    }

    public async Task<ProfileSessionResponse> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(request.CurrentPassword))
        {
            throw new BadRequestException("Vui lòng nhập mật khẩu hiện tại.");
        }

        var newPassword = request.NewPassword ?? string.Empty;
        if (newPassword.Length < 8
            || !newPassword.Any(char.IsUpper)
            || !newPassword.Any(char.IsLower)
            || !newPassword.Any(char.IsDigit)
            || !newPassword.Any(ch => !char.IsLetterOrDigit(ch)))
        {
            throw new BadRequestException(
                "Mật khẩu mới phải có tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt.");
        }

        if (string.Equals(request.CurrentPassword, newPassword, StringComparison.Ordinal))
        {
            throw new BadRequestException("Mật khẩu mới phải khác mật khẩu hiện tại.");
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());
        cancellationToken.ThrowIfCancellationRequested();
        if (user == null || !user.IsActive)
        {
            throw new UnauthorizedException("Tài khoản không tồn tại hoặc đã bị tạm khóa.");
        }

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, newPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => string.Equals(e.Code, "PasswordMismatch", StringComparison.OrdinalIgnoreCase)))
            {
                throw new BadRequestException("Mật khẩu hiện tại không đúng.");
            }

            throw new BadRequestException(
                "Mật khẩu mới không đáp ứng yêu cầu bảo mật (tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt).");
        }

        var roles = await _userManager.GetRolesAsync(user);
        var userInfo = new UserInfoResponse
        {
            Id = user.Id,
            Email = user.Email!,
            DisplayName = user.DisplayName,
            Roles = roles.ToList()
        };

        var token = request.RememberMe
            ? _jwtService.GenerateToken(userInfo, rememberMe: true)
            : _jwtService.GenerateToken(userInfo);

        return new ProfileSessionResponse(userInfo, token, "Đổi mật khẩu thành công.");
    }

    private async Task SafeRollbackAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Ghi log lỗi rollback nhưng không ném lại để tránh che khuất ngoại lệ gốc
            _logger.LogError("Database rollback failed ({ErrorType}).", ex.GetBaseException().GetType().Name);
        }
    }

    private static SqlException? FindSqlException(Exception? ex)
    {
        while (ex != null)
        {
            if (ex is SqlException sqlEx)
            {
                return sqlEx;
            }
            ex = ex.InnerException;
        }
        return null;
    }
}
