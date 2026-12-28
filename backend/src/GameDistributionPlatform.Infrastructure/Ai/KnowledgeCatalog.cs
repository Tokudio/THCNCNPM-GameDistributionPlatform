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
            "Mở trang Đăng ký (/register) để điền tên hiển thị, email và mật khẩu (tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt) tạo tài khoản GameVault. Sau khi đăng ký, mở trang Đăng nhập (/login) để sử dụng.", "/register"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770002"), "Đăng nhập, Ghi nhớ đăng nhập và Tài khoản bị khóa",
            "Mở trang Đăng nhập (/login) và nhập email cùng mật khẩu GameVault. Có thể chọn Ghi nhớ đăng nhập (Remember Me) để duy trì phiên lâu hơn và dùng nút Đăng xuất trong menu Tài khoản khi cần. Nếu tài khoản bị tạm khóa, bạn không thể đăng nhập hoặc đặt lại mật khẩu và cần liên hệ quản trị viên để được kiểm tra.", "/login"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770003"), "Tìm kiếm, lọc game và Cấu hình yêu cầu",
            "Khám phá Trang chủ (/store) hoặc mở danh mục Cửa hàng (/store/games), nhập tên game vào ô tìm kiếm, chọn thể loại, sắp xếp hoặc lọc theo khoảng giá (bộ lọc mức giá tính chính xác theo giá thực tế sau giảm giá). Chọn một game để xem mô tả, giá, cấu hình tối thiểu / đề nghị và đánh giá công khai.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770004"), "Nhận game miễn phí",
            "Đăng nhập, mở chi tiết game miễn phí (0 ₫) và bấm nút Nhận miễn phí để thêm ngay vào Thư viện của tôi.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770005"), "Xem và tải game đã sở hữu",
            "Đăng nhập rồi mở Thư viện của tôi (/library), chọn trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy mà không cần nhập mã kích hoạt bản quyền (License Key). Nếu đơn hàng đã được duyệt hoàn tiền, trò chơi sẽ bị gỡ khỏi Thư viện và không thể tải lại.", "/library"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770006"), "Xem và viết đánh giá game",
            "Mở chi tiết game và cuộn đến Đánh giá của người chơi để xem điểm trung bình (thang 1–5 sao) và danh sách đánh giá. Chỉ tài khoản đã đăng nhập và sở hữu game trong Thư viện mới tạo được đánh giá (mỗi tài khoản 1 đánh giá cho mỗi game, bình luận tối đa 1.000 ký tự) và có thể chỉnh sửa hoặc xóa đánh giá của mình. Đánh giá vi phạm có thể được quản trị viên kiểm duyệt ẩn khỏi danh sách công khai và điểm trung bình.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770008"), "Phương thức thanh toán và VNPay",
            "GameVault hỗ trợ thanh toán qua cổng VNPay, Ví của tôi, Thanh toán mô phỏng và nhận miễn phí cho trò chơi 0 ₫. Chọn game, mở chi tiết, tạo đơn và thanh toán tại trang Checkout. Với đơn hàng đang ở trạng thái Chờ thanh toán, bạn có thể linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng trên trang Checkout mà không bị khóa phương thức.", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770009"), "Ví cá nhân và Nạp tiền",
            "Xem số dư Ví ngay trên thanh điều hướng hoặc tại trang Ví của tôi (/wallet). Bạn có thể tạo yêu cầu nạp tiền chờ quản trị viên duyệt, theo dõi lịch sử giao dịch (nạp tiền, mua game, hoàn tiền) và dùng số dư Ví thanh toán đơn hàng ngay tại Checkout.", "/wallet"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770010"), "Lịch sử đơn hàng",
            "Mở Lịch sử đơn hàng (/orders) để xem các đơn đã mua, lọc theo trạng thái (Thành công, Chờ thanh toán, Thất bại, Đã hoàn tiền), tiếp tục thanh toán đơn đang chờ với khả năng linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng tại trang Checkout, hoặc gửi yêu cầu hoàn tiền.", "/orders"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770011"), "Chính sách hoàn tiền và trả lại game",
            "Người dùng có thể gửi Yêu cầu hoàn tiền tại Lịch sử đơn hàng (/orders) trong vòng 2 ngày (48 giờ) kể từ lúc mua, kèm lý do từ 10 đến 500 ký tự. Điều kiện: đơn đã thanh toán (Paid), tổng tiền lớn hơn 0 ₫ và game vẫn còn trong Thư viện. Quá 2 ngày không thể hoàn tiền. Khi quản trị viên duyệt, tiền hoàn trực tiếp về Ví và game bị gỡ khỏi Thư viện; nếu bị từ chối, game vẫn giữ nguyên trong Thư viện kèm ghi chú của Admin.", "/orders"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770012"), "Hỗ trợ trực tiếp với Admin",
            "Để chat trực tiếp (realtime) với Admin: bấm nút Chat với Admin trên đầu khung Trợ lý AI, mở mục Hỗ trợ trong menu Tài khoản hoặc cuối trang, hoặc truy cập trực tiếp trang Hỗ trợ (/support).", "/support"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770013"), "Quên mật khẩu qua Email OTP",
            "Mở trang Quên mật khẩu (/forgot-password), nhập email tài khoản để nhận mã OTP 6 số có hiệu lực 10 phút, sau đó nhập mã OTP cùng mật khẩu mới (tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt) để đặt lại.", "/forgot-password"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770014"), "Tải game trực tiếp trong Thư viện",
            "Sau khi mua hoặc nhận game miễn phí thành công, vào Thư viện (/library), mở trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy. Không cần nhập mã kích hoạt bản quyền (License Key); mọi trò chơi đang sở hữu đều sẵn sàng tải ngay. Nếu đơn hàng đã được duyệt hoàn tiền, trò chơi bị gỡ khỏi Thư viện và không thể tải lại.", "/library"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770015"), "Quản lý Hồ sơ cá nhân — Đổi tên hiển thị và Đổi mật khẩu",
            "Sau khi đăng nhập, mở trang Hồ sơ (/profile) để đổi tên hiển thị (2 đến 50 ký tự, cập nhật tức thì lên thanh điều hướng) hoặc đổi mật khẩu (nhập mật khẩu hiện tại và mật khẩu mới tối thiểu 8 ký tự gồm chữ hoa, chữ thường, chữ số, ký tự đặc biệt; phiên đăng nhập hiện tại vẫn được giữ nguyên). Nếu quên mật khẩu và không đăng nhập được, hãy dùng trang Quên mật khẩu (/forgot-password) qua mã Email OTP 6 số có hiệu lực 10 phút.", "/profile"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770016"), "Chế độ giao diện Sáng / Tối và Múi giờ Việt Nam",
            "Bấm nút biểu tượng Mặt trời / Mặt trăng ngay trên thanh điều hướng (hoặc góc trên bên phải trang Đăng nhập / Đăng ký) để chuyển nhanh giữa Chế độ tối (Dark Mode) và Chế độ sáng (Light Mode). Hệ thống tự động lưu lựa chọn giao diện trên trình duyệt và hiển thị ngày giờ theo múi giờ Việt Nam (+07:00).", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770017"), "Danh sách yêu thích (Wishlist)",
            "Sau khi đăng nhập, bấm nút Yêu thích trên thẻ game hoặc trang chi tiết để thêm hoặc bỏ game khỏi danh sách yêu thích. Xem toàn bộ game đã lưu tại trang Danh sách yêu thích (/wishlist) và bấm trực tiếp vào từng game để mở trang mua.", "/wishlist"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770018"), "Thông báo trên GameVault",
            "Sau khi đăng nhập, bấm vào biểu tượng chuông trên thanh điều hướng hoặc mở trang Thông báo (/notifications) để nhận cập nhật khi mua/nhận game thành công và khi yêu cầu hoàn tiền được duyệt hoặc từ chối, theo dõi số lượng chưa đọc và đánh dấu đã đọc.", "/notifications"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770019"), "Cấu hình máy yêu cầu của trò chơi",
            "Mở trang chi tiết bất kỳ trò chơi nào trong Cửa hàng (/store/games) và cuộn tới mục Cấu hình yêu cầu để xem thông số Tối thiểu và Đề nghị (khi trò chơi có cung cấp).", "/store/games"),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770020"), "Tính năng chưa hỗ trợ trên GameVault",
            "GameVault hiện chưa hỗ trợ Giỏ hàng mua nhiều game cùng lúc, nhập mã giảm giá / Voucher / Coupon, tặng game cho bạn bè (Gift) hay nhập mã CD Key / License Key. Bạn có thể lưu game vào Wishlist (/wishlist), mua từng game trực tiếp tại trang chi tiết, xem game đang giảm giá trực tiếp trên Cửa hàng (/store/games) và tải gói .zip ngay trong Thư viện (/library).", "/store/games"),
    ];

    internal IQueryable<Game> Published() => db.Games.AsNoTracking()
        .Where(game => game.Status == GameStatus.Published);

    internal static IQueryable<PublicGame> Project(IQueryable<Game> games) =>
        games.Select(game => new PublicGame(game.Id, game.Title,
            game.Description.Substring(0, 4000),
            game.GameCategories.Where(link => link.Category.IsActive).OrderBy(link => link.Category.Name)
                .ThenBy(link => link.CategoryId).Select(link => link.Category.Name).ToArray(),
            game.Price, game.Currency, game.DiscountPercent,
            game.MinimumRequirements, game.RecommendedRequirements,
            game.Developer, game.Publisher));

    internal static KnowledgeDocument Document(PublicGame game)
    {
        var specs = BuildSpecsLine(game);
        return new(Game, game.Id, Limit(AiText.Redact(game.Title), 200),
            AiText.Redact($"Thể loại: {Limit(string.Join(", ", game.Categories.Take(6)), 240)}. Mô tả: {game.Description}{specs}"),
            $"/store/games/{game.Id:D}");
    }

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

    internal static string CurrentPrice(PublicGame game)
    {
        var finalPrice = GameDistributionPlatform.Application.Orders.OrderPricing.Total(game.Price, game.DiscountPercent);
        var listText = AiGameDiscoveryService.FormatMoney(game.Price, game.Currency, isEnglish: false);
        var finalText = finalPrice == 0 ? "Miễn phí (0 ₫)" : AiGameDiscoveryService.FormatMoney(finalPrice, game.Currency, isEnglish: false);
        return game.DiscountPercent > 0 && game.Price > 0
            ? $"Giá niêm yết hiện tại: {listText}. Mức giảm hiện tại: {game.DiscountPercent}%. Giá sau giảm hiện tại: {finalText}."
            : $"Giá hiện tại: {finalText}. Mức giảm hiện tại: {game.DiscountPercent}%.";
    }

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

    private static string BuildSpecsLine(PublicGame game)
    {
        var parts = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(game.MinimumRequirements))
            parts.Add($"Cấu hình tối thiểu: {Limit(game.MinimumRequirements.Trim(), 300)}");
        if (!string.IsNullOrWhiteSpace(game.RecommendedRequirements))
            parts.Add($"Cấu hình đề nghị: {Limit(game.RecommendedRequirements.Trim(), 300)}");
        return parts.Count == 0 ? string.Empty : " " + string.Join(". ", parts) + ".";
    }

    private static string Limit(string text, int length) => text.Length <= length ? text
        : text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];
}

internal sealed record PublicGame(
    Guid Id, string Title, string Description, string[] Categories, decimal Price, string Currency, int DiscountPercent,
    string? MinimumRequirements = null, string? RecommendedRequirements = null,
    string? Developer = null, string? Publisher = null);
internal sealed record KnowledgeDocument(string Type, Guid Id, string Title, string Content, string Url);
internal sealed record KnowledgePart(KnowledgeDocument Document, int Ordinal, string Content, string Hash);
