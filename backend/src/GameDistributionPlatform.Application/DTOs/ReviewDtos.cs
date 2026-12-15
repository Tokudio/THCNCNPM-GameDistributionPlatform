using System.ComponentModel.DataAnnotations;

namespace GameDistributionPlatform.Application.DTOs;

public sealed record ReviewRequest([Range(1, 5)] int Rating, [StringLength(1000)] string? Comment);
public sealed record ReviewQuery([Range(1, int.MaxValue)] int PageNumber = 1, [Range(1, 50)] int PageSize = 10);
public sealed record ReviewResponse(Guid Id, Guid GameId, string DisplayName, int Rating, string? Comment,
    bool IsMine, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc);
public sealed record RatingSummary(double AverageRating, int TotalReviews);
