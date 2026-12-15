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
    public async Task<PageResponse<ReviewResponse>> GetReviewsAsync(Guid gameId, Guid? userId, ReviewQuery query, CancellationToken ct)
    {
        await RequirePublishedAsync(gameId, ct);
        var count = await ForGame(gameId).CountAsync(ct);
        var offset = (long)(query.PageNumber - 1) * query.PageSize;
        var items = offset >= count ? [] : await Project(ForGame(gameId)
            .OrderByDescending(review => review.CreatedAtUtc).ThenByDescending(review => review.Id)
            .Skip((int)offset).Take(query.PageSize), userId).ToArrayAsync(ct);
        return new(query.PageNumber, query.PageSize, count, (int)Math.Ceiling(count / (double)query.PageSize), items);
    }

    public async Task<RatingSummary> GetRatingSummaryAsync(Guid gameId, CancellationToken ct)
    {
        await RequirePublishedAsync(gameId, ct);
        return await ForGame(gameId).GroupBy(review => review.GameId)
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

    private IQueryable<GameReview> ForGame(Guid gameId) => db.GameReviews.AsNoTracking().Where(review => review.GameId == gameId);

    private IQueryable<ReviewResponse> Project(IQueryable<GameReview> rows, Guid? userId) =>
        from review in rows
        join user in db.Users on review.UserId equals user.Id
        select new ReviewResponse(review.Id, review.GameId, user.DisplayName, review.Rating, review.Comment,
            review.UserId == userId, review.CreatedAtUtc, review.UpdatedAtUtc);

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

    private static ReviewResponse Response(GameReview review, string name) =>
        new(review.Id, review.GameId, name, review.Rating, review.Comment, true, review.CreatedAtUtc, review.UpdatedAtUtc);
    private static ReviewException Duplicate() => new(409, "review_already_exists", "You already reviewed this game.");
    private static NotFoundException Missing() => new("Review was not found.");
}
