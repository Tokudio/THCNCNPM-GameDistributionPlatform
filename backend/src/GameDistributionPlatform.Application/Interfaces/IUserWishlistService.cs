using GameDistributionPlatform.Application.DTOs;

namespace GameDistributionPlatform.Application.Interfaces;

public interface IUserWishlistService
{
    Task<PageResponse<WishlistItemResponse>> GetMineAsync(
        Guid userId, WishlistQuery query, CancellationToken cancellationToken);
    Task<WishlistMembershipResponse> GetMembershipAsync(Guid userId, Guid gameId, CancellationToken cancellationToken);
    Task<WishlistStatusResponse> GetStatusAsync(Guid userId, IReadOnlyList<Guid> gameIds, CancellationToken cancellationToken);
    Task<AddWishlistResult> AddAsync(Guid userId, Guid gameId, CancellationToken cancellationToken);
    Task RemoveAsync(Guid userId, Guid gameId, CancellationToken cancellationToken);
}
