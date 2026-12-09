namespace GameDistributionPlatform.Domain.Entities;

public sealed class UserWishlist
{
    public Guid UserId { get; set; }
    public Guid GameId { get; set; }
    public DateTime AddedAt { get; set; }
}
