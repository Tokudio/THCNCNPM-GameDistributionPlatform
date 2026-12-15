namespace GameDistributionPlatform.Domain.Entities;

public sealed class GameReview
{
    private GameReview() { }

    public GameReview(Guid gameId, Guid userId, int rating, string? comment, DateTime now)
    {
        Id = Guid.NewGuid();
        GameId = gameId;
        UserId = userId;
        CreatedAtUtc = now;
        SetContent(rating, comment);
    }

    public Guid Id { get; private set; }
    public Guid GameId { get; private set; }
    public Guid UserId { get; private set; }
    public int Rating { get; private set; }
    public string? Comment { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    public void Edit(int rating, string? comment, DateTime now)
    {
        SetContent(rating, comment);
        UpdatedAtUtc = now;
    }

    private void SetContent(int rating, string? comment)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rating, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rating, 5);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(comment?.Length ?? 0, 1000);
        Rating = rating;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    }
}
