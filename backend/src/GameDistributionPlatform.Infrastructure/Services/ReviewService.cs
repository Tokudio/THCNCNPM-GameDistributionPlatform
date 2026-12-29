using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class ReviewService(AppDbContext db, TimeProvider clock) : IReviewService
{
    public async Task<PageResponse<ReviewResponse>> GetReviewsAsync(
        Guid gameId, Guid? userId, ReviewQuery query, CancellationToken ct, bool includeHidden = false)
    {
        await RequirePublishedAsync(gameId, ct);
        var scoped = includeHidden ? ForGame(gameId) : ForGame(gameId).Where(review => !review.IsHidden);
        var count = await scoped.CountAsync(ct);
        var offset = (long)(query.PageNumber - 1) * query.PageSize;
        var items = offset >= count ? [] : await Project(scoped
            .OrderByDescending(review => review.CreatedAtUtc).ThenByDescending(review => review.Id)
            .Skip((int)offset).Take(query.PageSize), userId).ToArrayAsync(ct);
        return new(query.PageNumber, query.PageSize, count, (int)Math.Ceiling(count / (double)query.PageSize), items);
    }

    public async Task<RatingSummary> GetRatingSummaryAsync(Guid gameId, CancellationToken ct)
    {
        await RequirePublishedAsync(gameId, ct);
        return await ForGame(gameId).Where(review => !review.IsHidden).GroupBy(review => review.GameId)
            .Select(group => new RatingSummary(group.Average(review => (double)review.Rating), group.Count()))
            .SingleOrDefaultAsync(ct) ?? new(0, 0);
    }

    public async Task<ReviewResponse?> GetMyReviewAsync(Guid gameId, Guid userId, CancellationToken ct)
    {
        await RequirePublishedAsync(gameId, ct);
        return await Project(ForGame(gameId).Where(review => review.UserId == userId), userId).SingleOrDefaultAsync(ct);
    }

    public async Task<ReviewResponse> CreateReviewAsync(Guid gameId, Guid userId, ReviewRequest request, CancellationToken ct)
    {
        var name = await RequireActiveAsync(userId, ct);
        await RequirePublishedAsync(gameId, ct);
        if (!await db.UserLibraries.AnyAsync(item => item.GameId == gameId && item.UserId == userId, ct))
            throw new ReviewException(403, "review_requires_ownership", "You must own the game to review it.");

        var existing = ForGame(gameId).Where(review => review.UserId == userId);
        if (await existing.AnyAsync(ct)) throw Duplicate();
        var review = new GameReview(gameId, userId, request.Rating, request.Comment, clock.GetUtcNow().UtcDateTime);
        db.GameReviews.Add(review);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            if (await existing.AnyAsync(ct)) throw Duplicate();
            throw;
        }
        return Response(review, name);
    }

    public async Task<ReviewResponse> UpdateReviewAsync(Guid gameId, Guid reviewId, Guid userId, ReviewRequest request, CancellationToken ct)
    {
        var name = await RequireActiveAsync(userId, ct);
        var review = await RequireAuthorAsync(gameId, reviewId, userId, ct);
        review.Edit(request.Rating, request.Comment, clock.GetUtcNow().UtcDateTime);
        await SaveExistingAsync(ct);
        return Response(review, name);
    }

    public async Task DeleteReviewAsync(Guid gameId, Guid reviewId, Guid userId, CancellationToken ct)
    {
        await RequireActiveAsync(userId, ct);
        db.GameReviews.Remove(await RequireAuthorAsync(gameId, reviewId, userId, ct));
        await SaveExistingAsync(ct);
    }

    public async Task<ReviewResponse> HideReviewAsync(Guid reviewId, Guid adminId, string? reason, CancellationToken ct)
    {
        var trimmed = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmed is not null && trimmed.Length > 300)
        {
            throw new BadRequestException("Ghi chú kiểm duyệt tối đa 300 ký tự.");
        }

        var review = await db.GameReviews.SingleOrDefaultAsync(item => item.Id == reviewId, ct)
            ?? throw new NotFoundException("Không tìm thấy đánh giá.");
        review.Hide(adminId, trimmed, clock.GetUtcNow().UtcDateTime);
        await SaveExistingAsync(ct);

        var authorName = await db.Users.AsNoTracking()
            .Where(user => user.Id == review.UserId)
            .Select(user => user.DisplayName)
            .SingleOrDefaultAsync(ct) ?? "Người dùng";
        return Response(review, authorName, isMine: review.UserId == adminId);
    }

    public async Task<ReviewResponse> RestoreReviewAsync(Guid reviewId, CancellationToken ct)
    {
        var review = await db.GameReviews.SingleOrDefaultAsync(item => item.Id == reviewId, ct)
            ?? throw new NotFoundException("Không tìm thấy đánh giá.");
        review.Restore();
        await SaveExistingAsync(ct);

        var authorName = await db.Users.AsNoTracking()
            .Where(user => user.Id == review.UserId)
            .Select(user => user.DisplayName)
            .SingleOrDefaultAsync(ct) ?? "Người dùng";
        return Response(review, authorName, isMine: false);
    }

    private IQueryable<GameReview> ForGame(Guid gameId) => db.GameReviews.AsNoTracking().Where(review => review.GameId == gameId);

    private IQueryable<ReviewResponse> Project(IQueryable<GameReview> rows, Guid? userId) =>
        from review in rows
        join user in db.Users on review.UserId equals user.Id
        select new ReviewResponse(review.Id, review.GameId, user.DisplayName, review.Rating, review.Comment,
            review.UserId == userId,
            DateTime.SpecifyKind(review.CreatedAtUtc, DateTimeKind.Utc),
            review.UpdatedAtUtc.HasValue ? DateTime.SpecifyKind(review.UpdatedAtUtc.Value, DateTimeKind.Utc) : null,
            review.IsHidden, review.ModerationNote,
            review.ModeratedAt.HasValue ? DateTime.SpecifyKind(review.ModeratedAt.Value, DateTimeKind.Utc) : null);

    private async Task RequirePublishedAsync(Guid gameId, CancellationToken ct)
    {
        if (!await db.Games.AnyAsync(game => game.Id == gameId && game.Status == GameStatus.Published, ct))
            throw new NotFoundException("Published game was not found.");
    }

    private async Task<string> RequireActiveAsync(Guid userId, CancellationToken ct) =>
        await db.Users.Where(user => user.Id == userId && user.IsActive).Select(user => user.DisplayName).SingleOrDefaultAsync(ct)
        ?? throw new UnauthorizedException("An active account is required.");

    private async Task<GameReview> RequireAuthorAsync(Guid gameId, Guid reviewId, Guid userId, CancellationToken ct)
    {
        var review = await db.GameReviews.SingleOrDefaultAsync(item => item.Id == reviewId && item.GameId == gameId, ct)
            ?? throw Missing();
        if (review.UserId != userId)
            throw new ReviewException(403, "review_author_required", "Only the author may change this review.");
        return review;
    }

    private async Task SaveExistingAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw Missing(); }
    }

    private static ReviewResponse Response(GameReview review, string name, bool isMine = true) =>
        new(review.Id, review.GameId, name, review.Rating, review.Comment, isMine,
            SpecifyUtc(review.CreatedAtUtc),
            SpecifyUtc(review.UpdatedAtUtc),
            review.IsHidden, review.ModerationNote,
            SpecifyUtc(review.ModeratedAt));

    private static DateTime SpecifyUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? SpecifyUtc(DateTime? value) =>
        value.HasValue ? SpecifyUtc(value.Value) : null;
    private static ReviewException Duplicate() => new(409, "review_already_exists", "You already reviewed this game.");
    private static NotFoundException Missing() => new("Review was not found.");
}
