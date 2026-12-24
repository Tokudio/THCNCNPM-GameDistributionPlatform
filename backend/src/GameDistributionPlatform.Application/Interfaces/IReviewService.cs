using GameDistributionPlatform.Application.DTOs;

namespace GameDistributionPlatform.Application.Interfaces;

public interface IReviewService
{
    Task<PageResponse<ReviewResponse>> GetReviewsAsync(Guid gameId, Guid? userId, ReviewQuery query, CancellationToken ct, bool includeHidden = false);
    Task<RatingSummary> GetRatingSummaryAsync(Guid gameId, CancellationToken ct);
    Task<ReviewResponse?> GetMyReviewAsync(Guid gameId, Guid userId, CancellationToken ct);
    Task<ReviewResponse> CreateReviewAsync(Guid gameId, Guid userId, ReviewRequest request, CancellationToken ct);
    Task<ReviewResponse> UpdateReviewAsync(Guid gameId, Guid reviewId, Guid userId, ReviewRequest request, CancellationToken ct);
    Task DeleteReviewAsync(Guid gameId, Guid reviewId, Guid userId, CancellationToken ct);
    Task<ReviewResponse> HideReviewAsync(Guid reviewId, Guid adminId, string? reason, CancellationToken ct);
    Task<ReviewResponse> RestoreReviewAsync(Guid reviewId, CancellationToken ct);
}
