using System.Data.Common;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.Infrastructure.Services;
using GameDistributionPlatform.Infrastructure.Tests.AuthService.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace GameDistributionPlatform.Infrastructure.Tests.Wishlist;

public sealed class UserWishlistServiceTests : IDisposable
{
    private static readonly DateTime SavedAt = new(2026, 11, 25, 0, 15, 0, DateTimeKind.Utc);
    private readonly SqliteAuthTestDb _fixture = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddsPublishedGameAndReplayPreservesUtcTimestamp(bool free)
    {
        await using var seed = _fixture.CreateContext();
        var user = NewUser();
        var game = TestGame(1);
        game.Price = free ? 0 : 50;
        seed.AddRange(user, game);
        await seed.SaveChangesAsync();

        var earliest = DateTime.UtcNow;
        await using var writer = _fixture.CreateContext();
        var first = await new UserWishlistService(writer).AddAsync(user.Id, game.Id, default);
        Assert.True(first.Created);
        Assert.Equal(game.Id, first.Membership.GameId);
        Assert.InRange(first.Membership.AddedAt, earliest, DateTime.UtcNow);
        Assert.Equal(DateTimeKind.Utc, first.Membership.AddedAt.Kind);

        await using var reader = _fixture.CreateContext();
        var service = new UserWishlistService(reader);
        var replay = await service.AddAsync(user.Id, game.Id, default);
        Assert.False(replay.Created);
        Assert.Equal(first.Membership, replay.Membership);
        Assert.Equal(DateTimeKind.Utc, replay.Membership.AddedAt.Kind);
        Assert.Equal(first.Membership, await service.GetMembershipAsync(user.Id, game.Id, default));
        Assert.Equal(1, await reader.UserWishlists.CountAsync());
        Assert.Empty(await reader.Orders.ToListAsync());
        Assert.Empty(await reader.Payments.ToListAsync());
        Assert.Empty(await reader.UserLibraries.ToListAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => new UserLibraryService(reader).GetMyGameAsync(user.Id, game.Id, default));
    }

    [Fact]
    public async Task PublishedOwnedGameCanBeSaved()
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var game = TestGame(1);
        var order = new Order { UserId = user.Id, OrderCode = "wishlist-test-order", Status = OrderStatus.Paid };
        var item = new OrderItem { Game = game, GameTitle = game.Title };
        order.Items.Add(item);
        item.UserLibrary = new UserLibrary { UserId = user.Id, Game = game, OrderItem = item };
        db.AddRange(user, order);
        await db.SaveChangesAsync();

        var result = await new UserWishlistService(db).AddAsync(user.Id, game.Id, default);

        Assert.True(result.Created);
        Assert.Equal(1, await db.UserLibraries.CountAsync());
        Assert.Equal(1, await db.Orders.CountAsync());
        Assert.Equal(0, await db.Payments.CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(GameStatus.Draft)]
    [InlineData(GameStatus.Archived)]
    public async Task RejectsUnavailableGame(GameStatus? status)
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var game = TestGame(1);
        db.Users.Add(user);
        if (status is { } value)
        {
            game.Status = value;
            db.Games.Add(game);
        }
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<NotFoundException>(() => new UserWishlistService(db).AddAsync(user.Id, game.Id, default));

        Assert.Equal("wishlist_game_unavailable", error.Code);
        Assert.False(await db.UserWishlists.AnyAsync());
    }

    [Theory]
    [InlineData(GameStatus.Draft)]
    [InlineData(GameStatus.Archived)]
    public async Task HidesUnpublishedGameAndRepublishRestoresSummaryWithCurrentPrice(GameStatus status)
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var game = TestGame(1);
        db.AddRange(user, game);
        await db.SaveChangesAsync();
        var service = new UserWishlistService(db);
        var saved = (await service.AddAsync(user.Id, game.Id, default)).Membership;
        game.Status = status;
        await db.SaveChangesAsync();

        var hidden = Assert.Single((await service.GetMineAsync(user.Id, new WishlistQuery(), default)).Items);
        Assert.Equal(new WishlistItemResponse(game.Id, saved.AddedAt, null), hidden);
        Assert.Equal(saved, await service.GetMembershipAsync(user.Id, game.Id, default));
        Assert.Equal(new[] { game.Id }, (await service.GetStatusAsync(user.Id, [game.Id], default)).SavedGameIds);
        var error = await Assert.ThrowsAsync<NotFoundException>(() => service.AddAsync(user.Id, game.Id, default));
        Assert.Equal("wishlist_game_unavailable", error.Code);

        game.Status = GameStatus.Published;
        game.Price = 111.25m;
        game.DiscountPercent = 10;
        await db.SaveChangesAsync();

        var visible = Assert.Single((await service.GetMineAsync(user.Id, new WishlistQuery(), default)).Items);
        Assert.Equal(saved.AddedAt, visible.AddedAt);
        Assert.Equal(DateTimeKind.Utc, visible.AddedAt.Kind);
        Assert.Equal(new WishlistGameSummaryResponse(game.Title, game.CoverImageUrl, 111.25m, "VND", 10), visible.Game);
    }

    [Fact]
    public async Task RemovesUnpublishedBookmarkRepeatedlyAndOnlyForRequester()
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var other = NewUser();
        var game = TestGame(1);
        game.Status = GameStatus.Archived;
        db.AddRange(user, other, game, Bookmark(user, game), Bookmark(other, game));
        await db.SaveChangesAsync();

        var service = new UserWishlistService(db);
        await service.RemoveAsync(user.Id, game.Id, default);
        await service.RemoveAsync(user.Id, game.Id, default);

        var error = await Assert.ThrowsAsync<NotFoundException>(() => service.GetMembershipAsync(user.Id, game.Id, default));
        Assert.Equal("wishlist_item_not_found", error.Code);
        Assert.Equal(other.Id, await db.UserWishlists.Select(bookmark => bookmark.UserId).SingleAsync());
    }

    [Fact]
    public async Task PaginatesOnlyRequesterWithStableOrderAndTwoReadQueries()
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var other = NewUser();
        var first = TestGame(1);
        var second = TestGame(2);
        var oldest = TestGame(3);
        var foreign = TestGame(4);
        db.AddRange(user, other, first, second, oldest, foreign, Bookmark(user, second), Bookmark(user, first),
            Bookmark(user, oldest, SavedAt.AddDays(-1)), Bookmark(other, foreign, SavedAt.AddDays(1)));
        await db.SaveChangesAsync();

        var counter = new ReaderCounter();
        await using var reader = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(db.Database.GetDbConnection()).AddInterceptors(counter).Options);
        var service = new UserWishlistService(reader);
        var page1 = await service.GetMineAsync(user.Id, new WishlistQuery { PageSize = 2 }, default);
        Assert.Equal(2, counter.Count);
        Assert.Equal(new[] { first.Id, second.Id }, page1.Items.Select(item => item.GameId));
        Assert.Equal(oldest.Id, Assert.Single((await service.GetMineAsync(user.Id,
            new WishlistQuery { PageSize = 2, PageNumber = 2 }, default)).Items).GameId);
        var beyond = await service.GetMineAsync(user.Id, new WishlistQuery { PageSize = 50, PageNumber = 1_000_000 }, default);
        Assert.Equal((1_000_000, 50, 3, 1), (beyond.PageNumber, beyond.PageSize, beyond.TotalCount, beyond.TotalPages));
        Assert.Empty(beyond.Items);
        Assert.Empty(reader.ChangeTracker.Entries());
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetMembershipAsync(user.Id, foreign.Id, default));
    }

    [Fact]
    public async Task StatusDeduplicatesAtLimitAndScopesResultsInOneQuery()
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var other = NewUser();
        var saved = TestGame(1);
        var foreign = TestGame(2);
        db.AddRange(user, other, saved, foreign, Bookmark(user, saved), Bookmark(other, foreign));
        await db.SaveChangesAsync();

        var counter = new ReaderCounter();
        await using var reader = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(db.Database.GetDbConnection()).AddInterceptors(counter).Options);
        var service = new UserWishlistService(reader);
        var ids = Enumerable.Repeat(saved.Id, 49).Append(foreign.Id).ToArray();
        var result = await service.GetStatusAsync(user.Id, ids, default);

        Assert.Equal(new[] { saved.Id }, result.SavedGameIds);
        Assert.Equal(1, counter.Count);
        await Assert.ThrowsAsync<BadRequestException>(() => service.GetStatusAsync(user.Id, [.. ids, saved.Id], default));
        await Assert.ThrowsAsync<BadRequestException>(() => service.GetStatusAsync(user.Id, [], default));
        await Assert.ThrowsAsync<BadRequestException>(() => service.GetStatusAsync(user.Id, [Guid.Empty], default));
        Assert.Equal(1, counter.Count);
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(1_000_001, 12)]
    [InlineData(1, 0)]
    [InlineData(1, 51)]
    public async Task RejectsInvalidPagination(int pageNumber, int pageSize)
    {
        await using var db = _fixture.CreateContext();
        await Assert.ThrowsAsync<BadRequestException>(() => new UserWishlistService(db).GetMineAsync(
            Guid.NewGuid(), new WishlistQuery { PageNumber = pageNumber, PageSize = pageSize }, default));
    }

    [Fact]
    public async Task RecoversFromActualSqliteDuplicateInGapBetweenReadAndWrite()
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var game = TestGame(1);
        db.AddRange(user, game);
        await db.SaveChangesAsync();

        await using var winner = _fixture.CreateContext();
        await using var loser = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(db.Database.GetDbConnection())
            .AddInterceptors(new InsertWinner(winner, Bookmark(user, game))).Options);

        var replay = await new UserWishlistService(loser).AddAsync(user.Id, game.Id, default);

        Assert.False(replay.Created);
        Assert.Equal(new WishlistMembershipResponse(game.Id, SavedAt), replay.Membership);
        Assert.Empty(loser.ChangeTracker.Entries());
        Assert.Equal(1, await loser.UserWishlists.CountAsync());
    }

    [Fact]
    public async Task SqliteEnforcesCompositeKeyAndForeignKeysAndCascadesForBothParents()
    {
        await using var db = _fixture.CreateContext();
        var user = NewUser();
        var other = NewUser();
        var first = TestGame(1);
        var second = TestGame(2);
        db.AddRange(user, other, first, second, Bookmark(user, first), Bookmark(other, first), Bookmark(other, second));
        await db.SaveChangesAsync();

        await using var duplicate = _fixture.CreateContext();
        duplicate.UserWishlists.Add(Bookmark(user, first));
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());

        await using var invalidUser = _fixture.CreateContext();
        await Assert.ThrowsAsync<DbUpdateException>(() => new UserWishlistService(invalidUser).AddAsync(Guid.NewGuid(), first.Id, default));
        await using var invalidGame = _fixture.CreateContext();
        invalidGame.UserWishlists.Add(new UserWishlist { UserId = user.Id, GameId = Guid.NewGuid(), AddedAt = SavedAt });
        await Assert.ThrowsAsync<DbUpdateException>(() => invalidGame.SaveChangesAsync());

        await db.Users.Where(account => account.Id == user.Id).ExecuteDeleteAsync();
        Assert.Equal(2, await db.UserWishlists.CountAsync());
        await db.Games.Where(game => game.Id == first.Id).ExecuteDeleteAsync();
        var remaining = await db.UserWishlists.AsNoTracking().SingleAsync();
        Assert.Equal(other.Id, remaining.UserId);
        Assert.Equal(second.Id, remaining.GameId);
    }

    public void Dispose() => _fixture.Dispose();

    private static ApplicationUser NewUser() => new() { Id = Guid.NewGuid() };

    private static Game TestGame(int number) => new()
    {
        Id = Guid.Parse($"10000000-0000-4000-8000-{number:D12}"),
        Title = $"Test Game {number}", Slug = $"test-game-{number}", Status = GameStatus.Published,
        CoverImageUrl = $"https://example.test/{number}.png", Price = 50
    };

    private static UserWishlist Bookmark(ApplicationUser user, Game game, DateTime? addedAt = null) =>
        new() { UserId = user.Id, GameId = game.Id, AddedAt = addedAt ?? SavedAt };

    private sealed class ReaderCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class InsertWinner(AppDbContext winner, UserWishlist bookmark) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            winner.UserWishlists.Add(bookmark);
            await winner.SaveChangesAsync(cancellationToken);
            return result;
        }
    }
}
