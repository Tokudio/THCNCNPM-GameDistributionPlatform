using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Configurations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class UserWishlistService(AppDbContext db) : IUserWishlistService
{
    private const int MaximumStatusIds = 50;

    public async Task<PageResponse<WishlistItemResponse>> GetMineAsync(
        Guid userId, WishlistQuery query, CancellationToken cancellationToken)
    {
        CatalogInput.Validate(query);
        var bookmarks = MyBookmarks(userId);
        var count = await bookmarks.CountAsync(cancellationToken);
        var page = bookmarks.OrderByDescending(bookmark => bookmark.AddedAt).ThenBy(bookmark => bookmark.GameId)
            .Skip((query.PageNumber - 1) * query.PageSize).Take(query.PageSize);
        var rows = await (
            from bookmark in page
            join game in PublishedGames() on bookmark.GameId equals game.Id into visibleGames
            from game in visibleGames.DefaultIfEmpty()
            orderby bookmark.AddedAt descending, bookmark.GameId
            select new WishlistItemResponse(bookmark.GameId, DateTime.SpecifyKind(bookmark.AddedAt, DateTimeKind.Utc),
                game == null ? null : new WishlistGameSummaryResponse(
                    game.Title, game.CoverImageUrl, game.Price, game.Currency, game.DiscountPercent)))
            .ToListAsync(cancellationToken);

        return new PageResponse<WishlistItemResponse>(query.PageNumber, query.PageSize, count,
            (int)Math.Ceiling((decimal)count / query.PageSize), rows);
    }

    public async Task<WishlistMembershipResponse> GetMembershipAsync(
        Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        ValidateGameId(gameId);
        return await FindMembershipAsync(MyBookmarks(userId), gameId, cancellationToken)
            ?? throw new NotFoundException("Game was not found in your wishlist.") { Code = "wishlist_item_not_found" };
    }

    public async Task<WishlistStatusResponse> GetStatusAsync(
        Guid userId, IReadOnlyList<Guid> gameIds, CancellationToken cancellationToken)
    {
        if (gameIds.Count is < 1 or > MaximumStatusIds || gameIds.Contains(Guid.Empty))
        {
            throw new BadRequestException($"Provide 1 to {MaximumStatusIds} valid, non-empty game IDs.");
        }

        var ids = gameIds.Distinct().ToArray();
        var saved = await MyBookmarks(userId).Where(bookmark => ids.Contains(bookmark.GameId))
            .Select(bookmark => bookmark.GameId).ToArrayAsync(cancellationToken);
        return new WishlistStatusResponse(saved);
    }

    public async Task<AddWishlistResult> AddAsync(Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        ValidateGameId(gameId);
        var bookmarks = MyBookmarks(userId);
        if (!await PublishedGames().AnyAsync(game => game.Id == gameId, cancellationToken))
        {
            throw new NotFoundException("Game is not available to add to your wishlist.") { Code = "wishlist_game_unavailable" };
        }

        var existing = await FindMembershipAsync(bookmarks, gameId, cancellationToken);
        if (existing is not null)
        {
            return new AddWishlistResult(existing, Created: false);
        }

        var bookmark = new UserWishlist { UserId = userId, GameId = gameId, AddedAt = DateTime.UtcNow };
        var entry = db.UserWishlists.Add(bookmark);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (IsDuplicateBookmark(error, bookmark))
        {
            entry.State = EntityState.Detached;
            existing = await FindMembershipAsync(bookmarks, gameId, cancellationToken);
            if (existing is null)
            {
                throw;
            }

            return new AddWishlistResult(existing, Created: false);
        }

        return new AddWishlistResult(new WishlistMembershipResponse(gameId, bookmark.AddedAt), Created: true);
    }

    public async Task RemoveAsync(Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        ValidateGameId(gameId);
        await MyBookmarks(userId).Where(bookmark => bookmark.GameId == gameId).ExecuteDeleteAsync(cancellationToken);
    }

    private IQueryable<UserWishlist> MyBookmarks(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedException("Invalid user identifier in authentication token.");
        }

        return db.UserWishlists.AsNoTracking().Where(bookmark => bookmark.UserId == userId);
    }

    private IQueryable<Game> PublishedGames() => db.Games.AsNoTracking().Where(game => game.Status == GameStatus.Published);

    private static Task<WishlistMembershipResponse?> FindMembershipAsync(
        IQueryable<UserWishlist> bookmarks, Guid gameId, CancellationToken cancellationToken) =>
        bookmarks.Where(bookmark => bookmark.GameId == gameId)
            .Select(bookmark => new WishlistMembershipResponse(bookmark.GameId, DateTime.SpecifyKind(bookmark.AddedAt, DateTimeKind.Utc)))
            .SingleOrDefaultAsync(cancellationToken);

    private static void ValidateGameId(Guid gameId)
    {
        if (gameId == Guid.Empty)
        {
            throw new BadRequestException("A non-empty game ID is required.");
        }
    }

    private static bool IsDuplicateBookmark(DbUpdateException error, UserWishlist bookmark)
    {
        if (error.Entries.Count != 1 || !ReferenceEquals(error.Entries[0].Entity, bookmark))
        {
            return false;
        }

        if (error.InnerException is SqlException sql)
        {
            return sql.Errors.Cast<SqlError>().Any(entry => entry.Number is 2601 or 2627 &&
                entry.Message.Contains($"'{UserWishlistConfiguration.PrimaryKeyName}'", StringComparison.Ordinal));
        }

        // Recognize the SQLite PK violation in tests without adding a SQLite production dependency.
        return error.InnerException is { } sqlite &&
            sqlite.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" &&
            sqlite.Message.Contains("'UNIQUE constraint failed: UserWishlists.UserId, UserWishlists.GameId'", StringComparison.Ordinal);
    }
}
