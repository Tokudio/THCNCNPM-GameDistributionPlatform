using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace GameDistributionPlatform.Application.DTOs;

public sealed class WishlistQuery
{
    [Range(1, 1_000_000)]
    public int PageNumber { get; init; } = 1;

    [Range(1, 50)]
    public int PageSize { get; init; } = 12;
}

public sealed record WishlistMembershipResponse(Guid GameId, DateTime AddedAt);

public sealed record WishlistItemResponse(Guid GameId, DateTime AddedAt, WishlistGameSummaryResponse? Game);

public sealed record WishlistGameSummaryResponse(
    string Title, string? CoverImageUrl,
    [property: JsonNumberHandling(JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString)]
    decimal Price, string Currency, int DiscountPercent);

public sealed record WishlistStatusResponse(IReadOnlyList<Guid> SavedGameIds);

public sealed record AddWishlistResult(WishlistMembershipResponse Membership, bool Created);
