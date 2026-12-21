using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal sealed class KnowledgeCatalog(AppDbContext db)
{
    internal const string Game = "Game";
    internal const string Guide = "Guide";
    internal const int MaxChunks = 192;

    internal static readonly IReadOnlyList<KnowledgeDocument> Guides =
    [
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770001"), "Đăng ký tài khoản",
            "Mở trang Create account để điền thông tin và tạo tài khoản GameVault. Sau khi đăng ký, mở trang Sign in để đăng nhập.", "/register"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770002"), "Đăng nhập",
            "Mở trang Sign in và nhập email cùng mật khẩu của tài khoản GameVault. Sau khi đăng nhập, bạn có thể truy cập My Library.", "/login"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770003"), "Tìm kiếm và lọc game",
            "Mở danh mục Store, nhập tên game vào ô tìm kiếm hoặc chọn thể loại trong bộ lọc. Chọn một game để xem mô tả và thông tin công khai.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770004"), "Nhận game miễn phí",
            "Đăng nhập, mở chi tiết game miễn phí và chọn Claim game nếu nút này khả dụng. Sau khi nhận thành công, game được thêm vào My Library.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770005"), "Xem game đã sở hữu",
            "Đăng nhập rồi mở My Library. Chọn một game trong thư viện để xem chi tiết game đã sở hữu.", "/library"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770006"), "Xem đánh giá game",
            "Mở chi tiết game và cuộn đến Đánh giá của người chơi để xem điểm trung bình và danh sách đánh giá. Chỉ tài khoản sở hữu game mới tạo được đánh giá.", "/store/games"),
    ];

    internal IQueryable<Game> Published() => db.Games.AsNoTracking()
        .Where(game => game.Status == GameStatus.Published);

    internal static IQueryable<PublicGame> Project(IQueryable<Game> games) =>
        games.Select(game => new PublicGame(game.Id, game.Title,
            game.Description.Substring(0, 4000),
            game.GameCategories.Where(link => link.Category.IsActive).OrderBy(link => link.Category.Name)
                .ThenBy(link => link.CategoryId).Select(link => link.Category.Name).ToArray(),
            game.Price, game.Currency, game.DiscountPercent));

    internal static KnowledgeDocument Document(PublicGame game) => new(Game, game.Id, Limit(AiText.Redact(game.Title), 200),
        AiText.Redact($"Thể loại: {Limit(string.Join(", ", game.Categories.Take(6)), 240)}. Mô tả: {game.Description}"),
        $"/store/games/{game.Id:D}");

    internal async Task<KnowledgeDocument> CategoryGuideAsync(CancellationToken ct)
    {
        var categories = await Published().SelectMany(game => game.GameCategories)
            .Where(link => link.Category.IsActive).Select(link => link.Category.Name).Distinct()
            .OrderBy(name => name).Take(20).ToListAsync(ct);
        var content = categories.Count == 0
            ? "Danh mục hiện không có thể loại cho game đang phát hành."
            : "Các thể loại có game đang phát hành: " + string.Join(", ", categories) + ".";
        return new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770007"), "Thể loại game trong Store",
            AiText.Redact(content), "/store/games");
    }

    internal static string CurrentPrice(PublicGame game) => string.Create(CultureInfo.InvariantCulture,
        $"Giá niêm yết hiện tại: {game.Price:0.00} {game.Currency}. Mức giảm hiện tại: {game.DiscountPercent}%.");

    internal static IEnumerable<KnowledgePart> Split(KnowledgeDocument document)
    {
        const int size = 800;
        var remaining = document.Content.Trim();
        for (var ordinal = 0; remaining.Length > 0; ordinal++)
        {
            var length = Math.Min(remaining.Length, size);
            if (length < remaining.Length)
            {
                var boundary = remaining.LastIndexOfAny([' ', '\n', '\r', '\t'], length - 1, length);
                if (boundary >= size / 2) length = boundary;
                else if (char.IsHighSurrogate(remaining[length - 1])) length--;
            }
            var content = $"{document.Title}\n{remaining[..length].Trim()}";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{document.Url}\n{content}")));
            yield return new(document, ordinal, content, hash);
            remaining = remaining[length..].TrimStart();
        }
    }

    private static string Limit(string text, int length) => text.Length <= length ? text
        : text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];
}

internal sealed record PublicGame(Guid Id, string Title, string Description, string[] Categories, decimal Price, string Currency,
    int DiscountPercent);
internal sealed record KnowledgeDocument(string Type, Guid Id, string Title, string Content, string Url);
internal sealed record KnowledgePart(KnowledgeDocument Document, int Ordinal, string Content, string Hash);
