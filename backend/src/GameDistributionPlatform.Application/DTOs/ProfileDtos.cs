using System.ComponentModel.DataAnnotations;

namespace GameDistributionPlatform.Application.DTOs;

public sealed class UpdateProfileRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên hiển thị.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Tên hiển thị phải từ 2 đến 50 ký tự.")]
    public string DisplayName { get; init; } = string.Empty;

    public bool RememberMe { get; init; }
}

public sealed class ChangePasswordRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Mật khẩu mới phải có tối thiểu 8 ký tự.")]
    public string NewPassword { get; init; } = string.Empty;

    public bool RememberMe { get; init; }
}

public sealed record ProfileSessionResponse(
    UserInfoResponse User,
    AuthResponse Token,
    string Message);

