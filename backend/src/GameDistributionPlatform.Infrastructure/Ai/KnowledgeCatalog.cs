using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using GameDistributionPlatform.Application.Ai;
using GameDistributionPlatform.Domain.Entities;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal sealed class KnowledgeCatalog(AppDbContext db)
{
    internal const string Game = "Game";
    internal const string Guide = "Guide";
    internal const int MaxChunks = AiOptions.DefaultMaxIndexedChunks;

    internal static readonly IReadOnlyList<KnowledgeDocument> Guides =
    [
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770001"), "Đăng ký tài khoản",
            "Mở trang Đăng ký (/register) để điền tên hiển thị, email và mật khẩu (tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt) tạo tài khoản GameVault. Sau khi đăng ký, mở trang Đăng nhập (/login) để sử dụng.", "/register", RagDocType.StoreGuide,
            EnglishTitle: "Register Account",
            EnglishContent: "Open the Register page (/register), enter your display name, email, and a strong password (at least 8 characters with uppercase, lowercase, digit, and special character) to create a GameVault account, then sign in at /login."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770002"), "Đăng nhập, Ghi nhớ đăng nhập và Tài khoản bị khóa",
            "Mở trang Đăng nhập (/login) và nhập email cùng mật khẩu GameVault. Có thể chọn Ghi nhớ đăng nhập (Remember Me) để duy trì phiên lâu hơn và dùng nút Đăng xuất trong menu Tài khoản khi cần. Nếu tài khoản bị tạm khóa, bạn không thể đăng nhập hoặc đặt lại mật khẩu và cần liên hệ quản trị viên để được kiểm tra.", "/login", RagDocType.Policy,
            EnglishTitle: "Sign In, Remember Me and Locked Accounts",
            EnglishContent: "Sign in at /login with your email and password. Enable Remember Me for longer sessions and sign out from the Account menu anytime. Locked or deactivated accounts cannot sign in or reset passwords and require administrator review."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770003"), "Tìm kiếm, lọc game và Cấu hình yêu cầu",
            "Khám phá Trang chủ (/store) hoặc mở danh mục Cửa hàng (/store/games), nhập tên game vào ô tìm kiếm, chọn thể loại, sắp xếp hoặc lọc theo khoảng giá (bộ lọc mức giá tính chính xác theo giá thực tế sau giảm giá). Chọn một game để xem mô tả, giá, cấu hình tối thiểu / đề nghị và đánh giá công khai.", "/store/games", RagDocType.StoreGuide,
            EnglishTitle: "Search, Filter Games and System Requirements",
            EnglishContent: "Browse Store Home (/store) or Store Catalog (/store/games) to search by title, filter by genre, sort, and filter by final discounted price range. Open any game to inspect descriptions, live pricing, minimum/recommended system requirements, and public reviews."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770004"), "Nhận game miễn phí",
            "Đăng nhập, mở chi tiết game miễn phí (0 ₫) và bấm nút Nhận miễn phí để thêm ngay vào Thư viện của tôi.", "/store/games", RagDocType.StoreGuide,
            EnglishTitle: "Claim Free Games",
            EnglishContent: "Sign in, open any free (0 VND) game detail page in the Store (/store/games), and click Claim Free to add it immediately to My Library (/library)."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770005"), "Xem và tải game đã sở hữu",
            "Đăng nhập rồi mở Thư viện của tôi (/library), chọn trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy mà không cần nhập mã kích hoạt bản quyền (License Key). Nếu đơn hàng đã được duyệt hoàn tiền, trò chơi sẽ bị gỡ khỏi Thư viện và không thể tải lại.", "/library", RagDocType.StoreGuide,
            EnglishTitle: "View and Download Owned Games",
            EnglishContent: "Sign in, open My Library (/library), select an owned game, and click Download to get the .zip package directly with no license key required. Refunded games are removed from My Library and can no longer be downloaded."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770006"), "Xem và viết đánh giá game",
            "Mở chi tiết game và cuộn đến Đánh giá của người chơi để xem điểm trung bình (thang 1–5 sao) và danh sách đánh giá. Chỉ tài khoản đã đăng nhập và sở hữu game trong Thư viện mới tạo được đánh giá (mỗi tài khoản 1 đánh giá cho mỗi game, bình luận tối đa 1.000 ký tự) và có thể chỉnh sửa hoặc xóa đánh giá của mình. Đánh giá vi phạm có thể được quản trị viên kiểm duyệt ẩn khỏi danh sách công khai và điểm trung bình.", "/store/games", RagDocType.Policy,
            EnglishTitle: "Player Ratings and Game Reviews",
            EnglishContent: "Open a game detail page to view 1–5 star ratings and reviews. Only signed-in users who own the game in My Library can post 1 review per game (1–5 stars, comment up to 1,000 characters), edit, or delete it. Admins can hide violating reviews."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770008"), "Phương thức thanh toán và VNPay",
            "GameVault hỗ trợ thanh toán qua cổng VNPay, Ví của tôi, Thanh toán mô phỏng và nhận miễn phí cho trò chơi 0 ₫. Chọn game, mở chi tiết, tạo đơn và thanh toán tại trang Checkout. Với đơn hàng đang ở trạng thái Chờ thanh toán, bạn có thể linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng trên trang Checkout mà không bị khóa phương thức.", "/store/games", RagDocType.Policy,
            EnglishTitle: "Payment Methods and VNPay Checkout",
            EnglishContent: "GameVault supports VNPay gateway, My Wallet, Mock Payment, and Free Claim for 0 VND games. While an order is Pending, you can freely switch between VNPay, My Wallet, and Mock Payment on Checkout without being locked."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770009"), "Ví cá nhân và Nạp tiền",
            "Xem số dư Ví ngay trên thanh điều hướng hoặc tại trang Ví của tôi (/wallet). GameVault hỗ trợ 2 cách nạp ví: Nạp qua VNPay tự động (cộng số dư tức thì ngay sau khi VNPay xác nhận, không cần chờ Admin duyệt) và Yêu cầu nạp tiền thủ công chờ quản trị viên duyệt. Bạn có thể theo dõi lịch sử giao dịch (nạp tiền VNPay/thủ công, mua game, hoàn tiền) và dùng số dư Ví thanh toán đơn hàng ngay tại Checkout.", "/wallet", RagDocType.StoreGuide,
            EnglishTitle: "My Wallet and Top-up Methods (VNPay & Manual)",
            EnglishContent: "View your balance in the header or on My Wallet (/wallet). GameVault supports two wallet top-up methods: automatic VNPay top-up (credited immediately after VNPay confirmation with no admin approval required) and manual top-up request (pending admin approval). Use your wallet balance to pay at Checkout."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770010"), "Lịch sử đơn hàng",
            "Mở Lịch sử đơn hàng (/orders) để xem các đơn đã mua, lọc theo trạng thái (Thành công, Chờ thanh toán, Thất bại, Đã hoàn tiền), tiếp tục thanh toán đơn đang chờ với khả năng linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng tại trang Checkout, hoặc gửi yêu cầu hoàn tiền.", "/orders", RagDocType.StoreGuide,
            EnglishTitle: "Order History",
            EnglishContent: "Open Order History (/orders) to view all orders, filter by status (Paid, Pending, Failed, Refunded), resume pending orders by switching freely between VNPay, My Wallet, and Mock Payment on Checkout, or request a refund."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770011"), "Chính sách hoàn tiền và trả lại game",
            "Người dùng có thể gửi Yêu cầu hoàn tiền tại Lịch sử đơn hàng (/orders) trong vòng 2 ngày (48 giờ) kể từ lúc mua, kèm lý do từ 10 đến 500 ký tự. Điều kiện: đơn đã thanh toán (Paid), tổng tiền lớn hơn 0 ₫ và game vẫn còn trong Thư viện. Quá 2 ngày không thể hoàn tiền. Khi quản trị viên duyệt, tiền hoàn trực tiếp về Ví và game bị gỡ khỏi Thư viện; nếu bị từ chối, game vẫn giữ nguyên trong Thư viện kèm ghi chú của Admin.", "/orders", RagDocType.Policy,
            EnglishTitle: "Refund and Game Return Policy",
            EnglishContent: "Submit a refund request in Order History (/orders) within 2 days (48 hours) of purchase with a 10–500 character reason. Eligible orders must be Paid, total > 0 VND (free games excluded), and still in My Library. Approved refunds credit My Wallet and remove the game from My Library."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770012"), "Hỗ trợ trực tiếp với Admin",
            "Để chat trực tiếp (realtime) với Admin: bấm nút Chat với Admin trên đầu khung Trợ lý AI, mở mục Hỗ trợ trong menu Tài khoản hoặc cuối trang, hoặc truy cập trực tiếp trang Hỗ trợ (/support).", "/support", RagDocType.StoreGuide,
            EnglishTitle: "Live Admin Support Chat",
            EnglishContent: "Chat live in real time with an Admin by clicking Live Support in the AI chatbox header, opening Support from the Account menu or footer, or navigating directly to /support."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770013"), "Quên mật khẩu qua Email OTP",
            "Mở trang Quên mật khẩu (/forgot-password), nhập email tài khoản để nhận mã OTP 6 số có hiệu lực 10 phút, sau đó nhập mã OTP cùng mật khẩu mới (tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt) để đặt lại.", "/forgot-password", RagDocType.StoreGuide,
            EnglishTitle: "Forgot Password via Email OTP",
            EnglishContent: "Open Forgot Password (/forgot-password), enter your email to receive a 6-digit Email OTP valid for 10 minutes, and submit the OTP with a strong new password (at least 8 characters with uppercase, lowercase, digit, and special character)."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770014"), "Tải game trực tiếp trong Thư viện",
            "Sau khi mua hoặc nhận game miễn phí thành công, vào Thư viện (/library), mở trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy. Không cần nhập mã kích hoạt bản quyền (License Key); mọi trò chơi đang sở hữu đều sẵn sàng tải ngay. Nếu đơn hàng đã được duyệt hoàn tiền, trò chơi bị gỡ khỏi Thư viện và không thể tải lại.", "/library", RagDocType.StoreGuide,
            EnglishTitle: "Direct .zip Game Downloads in My Library",
            EnglishContent: "After purchasing or claiming a free game, open My Library (/library) and click Download to get the .zip installer directly. No CD key or license key is needed. Refunded games are removed and cannot be downloaded."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770015"), "Quản lý Hồ sơ cá nhân — Đổi tên hiển thị và Đổi mật khẩu",
            "Sau khi đăng nhập, mở trang Hồ sơ (/profile) để đổi tên hiển thị (2 đến 50 ký tự, cập nhật tức thì lên thanh điều hướng) hoặc đổi mật khẩu (nhập mật khẩu hiện tại và mật khẩu mới tối thiểu 8 ký tự gồm chữ hoa, chữ thường, chữ số, ký tự đặc biệt; phiên đăng nhập hiện tại vẫn được giữ nguyên). Nếu quên mật khẩu và không đăng nhập được, hãy dùng trang Quên mật khẩu (/forgot-password) qua mã Email OTP 6 số có hiệu lực 10 phút.", "/profile", RagDocType.StoreGuide,
            EnglishTitle: "Profile Management — Display Name & Change Password",
            EnglishContent: "Open Profile (/profile) after signing in to change your display name (2–50 characters) or change your password while keeping your current session active. Use Forgot Password (/forgot-password) via 6-digit Email OTP if you cannot sign in."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770016"), "Chế độ giao diện Sáng / Tối và Múi giờ Việt Nam",
            "Bấm nút biểu tượng Mặt trời / Mặt trăng ngay trên thanh điều hướng (hoặc góc trên bên phải trang Đăng nhập / Đăng ký) để chuyển nhanh giữa Chế độ tối (Dark Mode) và Chế độ sáng (Light Mode). Hệ thống tự động lưu lựa chọn giao diện trên trình duyệt và hiển thị ngày giờ theo múi giờ Việt Nam (+07:00).", "/store/games", RagDocType.StoreGuide,
            EnglishTitle: "Dark / Light Mode and Vietnam Timezone",
            EnglishContent: "Click the Sun / Moon button in the header (or on Sign in / Register pages) to toggle Dark Mode and Light Mode; preference is saved in the browser. All timestamps use Vietnam local time (+07:00)."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770017"), "Danh sách yêu thích (Wishlist)",
            "Sau khi đăng nhập, bấm nút Yêu thích trên thẻ game hoặc trang chi tiết để thêm hoặc bỏ game khỏi danh sách yêu thích. Xem toàn bộ game đã lưu tại trang Danh sách yêu thích (/wishlist) và bấm trực tiếp vào từng game để mở trang mua.", "/wishlist", RagDocType.StoreGuide,
            EnglishTitle: "My Wishlist",
            EnglishContent: "After signing in, click the Wishlist heart button on any game card or detail page to save or remove titles. View all saved games on My Wishlist (/wishlist) and open them directly to buy."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770018"), "Thông báo trên GameVault",
            "Sau khi đăng nhập, bấm vào biểu tượng chuông trên thanh điều hướng hoặc mở trang Thông báo (/notifications) để nhận cập nhật khi mua/nhận game thành công, nạp ví VNPay thành công và khi yêu cầu hoàn tiền được duyệt hoặc từ chối, theo dõi số lượng chưa đọc và đánh dấu đã đọc.", "/notifications", RagDocType.StoreGuide,
            EnglishTitle: "GameVault Notifications",
            EnglishContent: "Click the notification bell in the header or open Notifications (/notifications) to view updates for completed purchases, free claims, automatic VNPay wallet top-ups, and approved or rejected refund requests, and mark them as read."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770019"), "Cấu hình máy yêu cầu của trò chơi",
            "Mở trang chi tiết bất kỳ trò chơi nào trong Cửa hàng (/store/games) và cuộn tới mục Cấu hình yêu cầu để xem thông số Tối thiểu và Đề nghị (khi trò chơi có cung cấp).", "/store/games", RagDocType.StoreGuide,
            EnglishTitle: "Game System Requirements",
            EnglishContent: "Open any game detail page in the Store (/store/games) and scroll to System Requirements to view Minimum and Recommended PC specifications when provided."),
        new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770020"), "Tính năng chưa hỗ trợ trên GameVault",
            "GameVault hiện chưa hỗ trợ Giỏ hàng mua nhiều game cùng lúc, nhập mã giảm giá / Voucher / Coupon, tặng game cho bạn bè (Gift) hay nhập mã CD Key / License Key. Bạn có thể lưu game vào Wishlist (/wishlist), mua từng game trực tiếp tại trang chi tiết, xem game đang giảm giá trực tiếp trên Cửa hàng (/store/games) và tải gói .zip ngay trong Thư viện (/library).", "/store/games", RagDocType.Policy,
            EnglishTitle: "Unsupported Features on GameVault",
            EnglishContent: "GameVault does not currently support a multi-game shopping cart, coupon/voucher promo codes, gifting games to friends, or CD/license key redemption. Save games to My Wishlist (/wishlist), buy directly on detail pages, and download .zip files in My Library (/library)."),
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
            game.Developer, game.Publisher, game.Slug, game.UpdatedAt ?? game.CreatedAt));

    internal static KnowledgeDocument Document(PublicGame game)
    {
        var specs = BuildSpecsLine(game);
        var bilingualGenres = BilingualGenreTaxonomy.FormatBilingualCategoryList(game.Categories, maxCount: 6);
        var normalizedGenres = BilingualGenreTaxonomy.NormalizeCategoryKeys(game.Categories);
        var finalPrice = GameDistributionPlatform.Application.Orders.OrderPricing.Total(game.Price, game.DiscountPercent);
        return new(Game, game.Id, Limit(AiText.Redact(game.Title), 200),
            AiText.Redact($"Thể loại: {Limit(bilingualGenres, 240)}. Mô tả: {game.Description}{specs}"),
            $"/store/games/{game.Id:D}",
            RagDocType.Game,
            normalizedGenres,
            finalPrice,
            "Published",
            RagAccessGroup.Public,
            game.UpdatedAtUtc ?? DateTime.UtcNow,
            game.Slug);
    }

    internal async Task<KnowledgeDocument> CategoryGuideAsync(CancellationToken ct)
    {
        var categories = await Published().SelectMany(game => game.GameCategories)
            .Where(link => link.Category.IsActive).Select(link => link.Category.Name).Distinct()
            .OrderBy(name => name).Take(20).ToListAsync(ct);
        var content = categories.Count == 0
            ? "Danh mục hiện không có thể loại cho game đang phát hành."
            : "Các thể loại có game đang phát hành: " + BilingualGenreTaxonomy.FormatBilingualCategoryList(categories, maxCount: 20) + ".";
        var englishContent = categories.Count == 0
            ? "The Store currently has no categories with published games."
            : "Store categories currently offering published games: " + BilingualGenreTaxonomy.FormatEnglishCategoryList(categories, maxCount: 20) + ".";
        return new(Guide, new Guid("888aa614-1d56-42a4-8db3-7c349f770007"), "Thể loại game trong Store",
            AiText.Redact(content), "/store/games", RagDocType.CategoryOverview,
            BilingualGenreTaxonomy.NormalizeCategoryKeys(categories), null, "Active", RagAccessGroup.Public, DateTime.UtcNow,
            EnglishTitle: "Store Game Categories",
            EnglishContent: AiText.Redact(englishContent));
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

    internal static string CurrentPriceEnglish(PublicGame game)
    {
        var finalPrice = GameDistributionPlatform.Application.Orders.OrderPricing.Total(game.Price, game.DiscountPercent);
        var listText = AiGameDiscoveryService.FormatMoney(game.Price, game.Currency, isEnglish: true);
        var finalText = finalPrice == 0 ? "Free (0 VND)" : AiGameDiscoveryService.FormatMoney(finalPrice, game.Currency, isEnglish: true);
        return game.DiscountPercent > 0 && game.Price > 0
            ? $"Price: {finalText} ({game.DiscountPercent}% off from {listText})."
            : $"Price: {finalText}.";
    }

    internal static IEnumerable<KnowledgePart> Split(KnowledgeDocument document) =>
        KnowledgeChunker.Split(document);

    internal static StructuredKnowledgeChunk ToStructuredChunk(KnowledgePart part, string version)
    {
        var doc = part.Document;
        var chunkId = HybridKnowledgeRetrievalService.BuildPartKey(doc.Type, doc.Id, part.Ordinal);
        var metadata = new KnowledgeChunkMetadata(
            ChunkId: chunkId,
            DocumentId: doc.Id,
            DocType: doc.DocType,
            SourceType: doc.Type,
            SourceUrl: doc.Url,
            HeadingPath: part.HeadingPath ?? doc.Title,
            Categories: doc.Categories ?? [],
            PriceVnd: doc.PriceVnd,
            DocumentStatus: doc.DocumentStatus,
            AccessGroup: doc.AccessGroup,
            Version: version,
            UpdatedAtUtc: doc.UpdatedAtUtc ?? DateTime.UtcNow,
            Slug: doc.Slug);
        return new StructuredKnowledgeChunk(metadata, doc.Title, part.Content, part.Hash, part.Ordinal, doc.EnglishTitle, doc.EnglishContent);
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
    string? Developer = null, string? Publisher = null,
    string? Slug = null, DateTime? UpdatedAtUtc = null);
internal sealed record KnowledgeDocument(
    string Type,
    Guid Id,
    string Title,
    string Content,
    string Url,
    RagDocType DocType = RagDocType.StoreGuide,
    IReadOnlyList<string>? Categories = null,
    decimal? PriceVnd = null,
    string DocumentStatus = "Active",
    RagAccessGroup AccessGroup = RagAccessGroup.Public,
    DateTime? UpdatedAtUtc = null,
    string? Slug = null,
    string? EnglishTitle = null,
    string? EnglishContent = null);
internal sealed record KnowledgePart(KnowledgeDocument Document, int Ordinal, string Content, string Hash, string? HeadingPath = null);
