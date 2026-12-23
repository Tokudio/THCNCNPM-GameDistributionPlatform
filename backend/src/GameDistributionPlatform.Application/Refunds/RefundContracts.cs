using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Enums;

namespace GameDistributionPlatform.Application.Refunds;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateRefundRequestBody
{
    [Required(ErrorMessage = "Vui lòng nhập lý do hoàn tiền.")]
    [StringLength(500, MinimumLength = 10, ErrorMessage = "Lý do hoàn tiền cần có từ 10 đến 500 ký tự.")]
    public string Reason { get; init; } = string.Empty;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ApproveRefundRequestBody
{
    [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự.")]
    public string? AdminNote { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class RejectRefundRequestBody
{
    [Required(ErrorMessage = "Vui lòng nhập lý do từ chối hoàn tiền.")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "Lý do từ chối cần có từ 5 đến 500 ký tự.")]
    public string AdminNote { get; init; } = string.Empty;
}

public sealed class RefundQuery
{
    [Range(1, 1_000_000)]
    public int PageNumber { get; init; } = 1;

    [Range(1, 50)]
    public int PageSize { get; init; } = 12;
}

public sealed class AdminRefundQuery
{
    [Range(1, 1_000_000)]
    public int PageNumber { get; init; } = 1;

    [Range(1, 50)]
    public int PageSize { get; init; } = 20;

    [StringLength(100)]
    public string? Search { get; init; }

    [EnumDataType(typeof(RefundRequestStatus))]
    public RefundRequestStatus? Status { get; init; }
}

public sealed record RefundRequestDto(
    Guid Id,
    Guid OrderId,
    string OrderCode,
    Guid UserId,
    string UserDisplayName,
    string UserEmail,
    Guid GameId,
    string GameTitle,
    string? CoverImageUrl,
    [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)]
    decimal Amount,
    string Currency,
    string Reason,
    RefundRequestStatus Status,
    string? AdminNote,
    Guid? ReviewedByAdminId,
    DateTime? ReviewedAt,
    DateTime PurchasedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public interface IRefundService
{
    Task<RefundRequestDto> CreateAsync(Guid userId, Guid orderId, string reason, CancellationToken cancellationToken);
    Task<PageResponse<RefundRequestDto>> GetMineAsync(Guid userId, RefundQuery query, CancellationToken cancellationToken);
    Task<PageResponse<RefundRequestDto>> GetAdminListAsync(AdminRefundQuery query, CancellationToken cancellationToken);
    Task<RefundRequestDto> ApproveAsync(Guid adminUserId, Guid refundRequestId, string? adminNote, CancellationToken cancellationToken);
    Task<RefundRequestDto> RejectAsync(Guid adminUserId, Guid refundRequestId, string adminNote, CancellationToken cancellationToken);
}

