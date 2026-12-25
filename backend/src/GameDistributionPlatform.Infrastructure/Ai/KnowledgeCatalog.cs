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
            "Mở trang Đăng ký để điền tên hiển thị, email và mật khẩu tạo tài khoản GameVault. Sau khi đăng ký, mở trang Đăng nhập để sử dụng.", "/register"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770002"), "Đăng nhập và Ghi nhớ đăng nhập",
            "Mở trang Đăng nhập và nhập email cùng mật khẩu GameVault. Có thể chọn Ghi nhớ đăng nhập (Remember Me) để duy trì phiên lâu hơn.", "/login"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770003"), "Tìm kiếm và lọc game",
            "Mở danh mục Cửa hàng (/store/games), nhập tên game vào ô tìm kiếm, chọn thể loại hoặc lọc theo khoảng giá (bộ lọc mức giá tính chính xác theo giá thực tế sau giảm giá). Chọn một game để xem mô tả, giá và đánh giá công khai.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770004"), "Nhận game miễn phí",
            "Đăng nhập, mở chi tiết game miễn phí (0 ₫) và bấm nút Nhận miễn phí để thêm ngay vào Thư viện của tôi.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770005"), "Xem và tải game đã sở hữu",
            "Đăng nhập rồi mở Thư viện của tôi (/library), chọn trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy mà không cần nhập mã kích hoạt bản quyền (License Key). Nếu đơn hàng đã được duyệt hoàn tiền, trò chơi sẽ bị gỡ khỏi Thư viện và không thể tải lại.", "/library"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770006"), "Xem và viết đánh giá game",
            "Mở chi tiết game và cuộn đến Đánh giá của người chơi để xem điểm trung bình và danh sách đánh giá. Chỉ tài khoản sở hữu game mới tạo được đánh giá. Đánh giá vi phạm có thể được quản trị viên kiểm duyệt ẩn khỏi danh sách công khai và điểm trung bình.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770008"), "Phương thức thanh toán và VNPay",
            "GameVault hỗ trợ thanh toán qua cổng VNPay, Ví của tôi, Thanh toán mô phỏng và nhận miễn phí cho trò chơi 0 ₫. Chọn game, mở chi tiết, tạo đơn và thanh toán tại trang Checkout. Với đơn hàng đang ở trạng thái Chờ thanh toán, bạn có thể linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng trên trang Checkout mà không bị khóa phương thức.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770009"), "Ví cá nhân và Nạp tiền",
            "Xem số dư Ví ngay trên thanh điều hướng hoặc tại trang Ví của tôi. Người dùng có thể gửi yêu cầu nạp tiền để quản trị viên duyệt và dùng số dư Ví thanh toán đơn hàng.", "/wallet"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770010"), "Lịch sử đơn hàng",
            "Mở Lịch sử đơn hàng để xem các đơn đã mua, lọc trạng thái (Thành công, Chờ thanh toán, Đã hoàn tiền, Thất bại) và tiếp tục thanh toán đơn đang chờ với khả năng linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng tại trang Checkout.", "/orders"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770011"), "Chính sách hoàn tiền và trả lại game",
            "Người dùng có thể gửi Yêu cầu hoàn tiền tại Lịch sử đơn hàng trong vòng 2 ngày (48 giờ) kể từ lúc mua. Điều kiện: đơn đã thanh toán, tổng tiền lớn hơn 0 ₫ và game vẫn trong Thư viện. Quá 2 ngày không thể hoàn tiền. Khi quản trị viên duyệt, tiền hoàn về Ví và game bị gỡ khỏi Thư viện.", "/orders"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770012"), "Hỗ trợ trực tiếp với Admin",
            "Để chat trực tiếp (realtime) với Admin: bấm nút Chat với Admin trên đầu khung Trợ lý AI, mở mục Hỗ trợ trong menu Tài khoản hoặc cuối trang, hoặc truy cập trang Hỗ trợ trực tiếp.", "/support"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770013"), "Quên mật khẩu qua Email OTP",
            "Mở trang Quên mật khẩu (/forgot-password), nhập email tài khoản để nhận mã OTP 6 số có hiệu lực 10 phút, sau đó nhập mã OTP cùng mật khẩu mới để đặt lại.", "/forgot-password"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770014"), "Tải game trực tiếp trong Thư viện",
            "Sau khi mua hoặc nhận game miễn phí thành công, vào Thư viện (/library), mở trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy. Không cần nhập mã kích hoạt bản quyền (License Key); mọi trò chơi đang sở hữu đều sẵn sàng tải ngay. Nếu đơn hàng đã được duyệt hoàn tiền, trò chơi bị gỡ khỏi Thư viện và không thể tải lại.", "/library"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770015"), "Quản lý Hồ sơ cá nhân — Đổi tên hiển thị và Đổi mật khẩu",
            "Sau khi đăng nhập, mở trang Hồ sơ (/profile) để đổi tên hiển thị (2 đến 50 ký tự, cập nhật tức thì lên thanh điều hướng) hoặc đổi mật khẩu (nhập mật khẩu hiện tại và mật khẩu mới đạt yêu cầu bảo mật; phiên đăng nhập hiện tại vẫn được giữ nguyên). Nếu quên mật khẩu và không đăng nhập được, hãy dùng trang Quên mật khẩu (/forgot-password) qua mã Email OTP 6 số có hiệu lực 10 phút.", "/profile"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770016"), "Chế độ giao diện Sáng / Tối (Dark / Light Mode)",
            "Bấm nút biểu tượng Mặt trời / Mặt trăng ngay trên thanh điều hướng (hoặc góc trên bên phải trang Đăng nhập / Đăng ký) để chuyển nhanh giữa Chế độ tối (Dark Mode) và Chế độ sáng (Light Mode). Hệ thống tự động lưu lựa chọn giao diện trên trình duyệt cho những lần truy cập sau.", "/store/games"),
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
