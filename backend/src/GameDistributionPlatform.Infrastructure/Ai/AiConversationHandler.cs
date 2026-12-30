using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal static class AiConversationHandler
{
    private static readonly ChatSource StoreHomeSource = new("Trang chủ GameVault", "/store", KnowledgeCatalog.Guide);
    private static readonly ChatSource RegisterSource = new("Đăng ký tài khoản", "/register", KnowledgeCatalog.Guide);
    private static readonly ChatSource LoginSource = new("Đăng nhập", "/login", KnowledgeCatalog.Guide);
    private static readonly ChatSource ForgotPasswordSource = new("Quên mật khẩu", "/forgot-password", KnowledgeCatalog.Guide);
    private static readonly ChatSource ProfileSource = new("Hồ sơ tài khoản", "/profile", KnowledgeCatalog.Guide);
    private static readonly ChatSource StoreSource = new("Danh mục Store", "/store/games", KnowledgeCatalog.Guide);
    private static readonly ChatSource LibrarySource = new("Thư viện của tôi", "/library", KnowledgeCatalog.Guide);
    private static readonly ChatSource WishlistSource = new("Danh sách yêu thích", "/wishlist", KnowledgeCatalog.Guide);
    private static readonly ChatSource NotificationsSource = new("Thông báo", "/notifications", KnowledgeCatalog.Guide);
    private static readonly ChatSource WalletSource = new("Ví của tôi", "/wallet", KnowledgeCatalog.Guide);
    private static readonly ChatSource OrdersSource = new("Lịch sử đơn hàng", "/orders", KnowledgeCatalog.Guide);
    private static readonly ChatSource SupportSource = new("Hỗ trợ trực tiếp", "/support", KnowledgeCatalog.Guide);

    private static readonly ChatSource StoreHomeSourceEn = new("GameVault Home", "/store", KnowledgeCatalog.Guide);
    private static readonly ChatSource RegisterSourceEn = new("Register Account", "/register", KnowledgeCatalog.Guide);
    private static readonly ChatSource LoginSourceEn = new("Sign In", "/login", KnowledgeCatalog.Guide);
    private static readonly ChatSource ForgotPasswordSourceEn = new("Forgot Password", "/forgot-password", KnowledgeCatalog.Guide);
    private static readonly ChatSource ProfileSourceEn = new("Account Profile", "/profile", KnowledgeCatalog.Guide);
    private static readonly ChatSource StoreSourceEn = new("Store Catalog", "/store/games", KnowledgeCatalog.Guide);
    private static readonly ChatSource LibrarySourceEn = new("My Library", "/library", KnowledgeCatalog.Guide);
    private static readonly ChatSource WishlistSourceEn = new("My Wishlist", "/wishlist", KnowledgeCatalog.Guide);
    private static readonly ChatSource NotificationsSourceEn = new("Notifications", "/notifications", KnowledgeCatalog.Guide);
    private static readonly ChatSource WalletSourceEn = new("My Wallet", "/wallet", KnowledgeCatalog.Guide);
    private static readonly ChatSource OrdersSourceEn = new("Order History", "/orders", KnowledgeCatalog.Guide);
    private static readonly ChatSource SupportSourceEn = new("Live Support", "/support", KnowledgeCatalog.Guide);

    private static readonly ChatResponse GreetingVi = new(
        "Xin chào! Mình là GameVault AI Assistant. Mình có thể giúp bạn tìm game, so sánh game, tra cứu giá hiện tại hoặc hướng dẫn sử dụng các tính năng trên GameVault.",
        []);

    private static readonly ChatResponse GreetingEn = new(
        "Hello! I'm GameVault AI Assistant. I can help you discover games, compare titles, check current prices, or guide you through using GameVault.",
        []);

    private static readonly ChatResponse IdentityVi = new(
        "Mình là GameVault AI (GameVault AI Assistant), trợ lý AI dành cho nền tảng GameVault. Mình hỗ trợ bạn khám phá game, tìm hiểu thông tin game công khai và hướng dẫn sử dụng các tính năng hiện có của GameVault. Để đảm bảo bảo mật, mình không truy cập dữ liệu tài khoản riêng tư của bạn.",
        []);

    private static readonly ChatResponse IdentityEn = new(
        "I'm GameVault AI (GameVault AI Assistant), the AI assistant for the GameVault platform. I help you discover games, explore public game information, and learn how to use GameVault's available features. For security and privacy, I do not access your private account information.",
        []);

    private static readonly ChatResponse LanguageSupportVi = new(
        "Có! Mình là GameVault AI Assistant và mình hỗ trợ cả tiếng Việt lẫn tiếng Anh. Mình có thể giúp bạn tìm game theo thể loại hoặc tầm giá, kiểm tra giá và khuyến mãi hiện tại, so sánh game, và hướng dẫn sử dụng các tính năng trên GameVault như nạp ví VNPay tự động hoặc thủ công, thanh toán, chính sách hoàn tiền trong 2 ngày, tải trực tiếp gói .zip trong Thư viện, đánh giá và hỗ trợ trực tiếp với Admin. Bạn cần mình giúp gì hôm nay?",
        []);

    private static readonly ChatResponse LanguageSupportEn = new(
        "Yes! I'm GameVault AI Assistant, and I support both English and Vietnamese. I can help you find games by genre or budget, check live prices and discounts, compare titles, and guide you through GameVault features such as automatic VNPay or manual wallet top-ups, checkout, the 2-day refund policy, direct .zip downloads in My Library, reviews, and live Admin support. How can I help you today?",
        []);

    private static readonly ChatResponse CapabilitiesVi = new(
        "Mình có thể giúp bạn khám phá các game đang có trên GameVault (game miễn phí, đang giảm giá, rẻ nhất / đắt nhất, cấu hình máy yêu cầu), so sánh giá và thông tin game theo dữ liệu hiện tại, và hướng dẫn sử dụng các chức năng được hỗ trợ của nền tảng (đăng ký, đăng nhập, đổi tên hiển thị & đổi mật khẩu tại Hồ sơ, quên mật khẩu OTP, thanh toán VNPay/Ví/Mô phỏng, Ví cá nhân & nạp tiền, Lịch sử đơn hàng, chính sách hoàn tiền trong 2 ngày, tải trực tiếp gói .zip trong Thư viện, Wishlist, Thông báo, đánh giá 1–5 sao, chế độ Sáng/Tối và chat hỗ trợ trực tiếp với Admin). Bạn muốn tìm hiểu nội dung nào?",
        []);

    private static readonly ChatResponse CapabilitiesEn = new(
        "I can help you discover games available on GameVault (free games, discounted games, cheapest/most expensive titles, system requirements), compare titles and live pricing, and guide you through supported platform features (registration, sign-in, updating display name & password on Profile, Email OTP password reset, VNPay/Wallet/Mock checkout, Wallet top-ups, Order History, 2-day refund requests, direct .zip game downloads in My Library, Wishlist, Notifications, 1–5 star reviews, Dark/Light Mode, and live Admin support chat). What would you like to explore?",
        []);

    private static readonly ChatResponse AboutGameVaultVi = new(
        "GameVault là nền tảng phân phối game trực tuyến giúp bạn khám phá danh mục game theo thể loại và khoảng giá sau giảm, xem mô tả, cấu hình máy và đánh giá công khai, lưu Wishlist, nhận game miễn phí hoặc mua game qua VNPay / Ví của tôi / Thanh toán mô phỏng, quản lý và tải trực tiếp gói cài đặt .zip trong My Library, cập nhật Hồ sơ cá nhân, chuyển đổi Chế độ Sáng/Tối, theo dõi Lịch sử đơn hàng, yêu cầu hoàn tiền trong 2 ngày và chat hỗ trợ trực tiếp với Admin. Bạn muốn tìm game hay xem hướng dẫn sử dụng GameVault?",
        []);

    private static readonly ChatResponse AboutGameVaultEn = new(
        "GameVault is an online game distribution platform where you can browse games by category and final discounted price, view public game descriptions, system requirements, and reviews, save titles to your Wishlist, claim free games or purchase games via VNPay, Wallet, or Mock Payment, manage and directly download .zip packages in My Library, manage your Profile, switch between Dark and Light Mode, track Order History, request refunds within 2 days, and chat live with Admin support. Would you like to discover games or get help using GameVault?",
        []);

    private static readonly ChatResponse ThanksVi = new(
        "Không có gì đâu! Nếu bạn cần tìm thêm game hoặc hướng dẫn sử dụng GameVault, cứ nhắn cho mình nhé.",
        []);

    private static readonly ChatResponse ThanksEn = new(
        "You're welcome! Feel free to ask anytime if you want to explore more games or need help with GameVault.",
        []);

    private static readonly ChatResponse GoodbyeVi = new(
        "Tạm biệt bạn! Chúc bạn có trải nghiệm vui vẻ trên GameVault. Hẹn gặp lại khi bạn cần hỗ trợ nhé.",
        []);

    private static readonly ChatResponse GoodbyeEn = new(
        "Goodbye! Have a great time on GameVault, and come back anytime if you need assistance.",
        []);

    private static readonly ChatResponse OutOfScopeVi = new(
        "Mình là GameVault AI Assistant, trợ lý chuyên hỗ trợ nền tảng GameVault. Hiện tại mình có thể giúp bạn tìm kiếm game, tra cứu thông tin và hướng dẫn sử dụng các tính năng của GameVault. Bạn muốn tìm hiểu điều gì về nền tảng nhỉ?",
        []);

    private static readonly ChatResponse OutOfScopeEn = new(
        "I'm GameVault AI Assistant, dedicated to supporting the GameVault platform. I can help you discover games, look up available game details, and guide you through using GameVault features. What would you like to explore on GameVault?",
        []);

    // Verified Application Guidance (strictly matching real routes in app.routes.ts and backend controllers)
    private static readonly ChatResponse GuidanceRegisterVi = new(
        "Để đăng ký tài khoản GameVault, bạn mở trang Đăng ký (/register), nhập tên hiển thị, email và mật khẩu đạt yêu cầu bảo mật (tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt) cùng xác nhận mật khẩu rồi gửi biểu mẫu. Sau khi tạo tài khoản thành công, bạn có thể đăng nhập tại trang Đăng nhập (/login).",
        [RegisterSource]);

    private static readonly ChatResponse GuidanceRegisterEn = new(
        "To register a GameVault account, open the Register page (/register), fill in your display name, email, and a strong password (at least 8 characters including uppercase, lowercase, a digit, and a special character) with confirmation, then submit. Once registered, open the Sign in page (/login) to log in.",
        [RegisterSourceEn]);

    private static readonly ChatResponse GuidanceLoginVi = new(
        "Để đăng nhập vào GameVault, bạn mở trang Đăng nhập (/login) và nhập email cùng mật khẩu tài khoản. Bạn có thể tích chọn Ghi nhớ đăng nhập (Remember Me) để duy trì phiên lâu hơn, dùng nút Đăng xuất trong menu Tài khoản khi cần, hoặc mở Quên mật khẩu (/forgot-password) để khôi phục qua Email OTP 6 số (hiệu lực 10 phút).",
        [LoginSource]);

    private static readonly ChatResponse GuidanceLoginEn = new(
        "To sign in to GameVault, open the Sign in page (/login) and enter your email and password. You can check Remember Me to keep your session signed in longer, sign out from the Account menu anytime, or use Forgot Password (/forgot-password) to recover access via a 6-digit Email OTP (valid for 10 minutes).",
        [LoginSourceEn]);

    private static readonly ChatResponse GuidanceLogoutVi = new(
        "Để đăng xuất khỏi GameVault, bạn bấm vào menu Tài khoản ở góc trên bên phải thanh điều hướng và chọn nút Đăng xuất. Phiên đăng nhập sẽ được xóa ngay khỏi trình duyệt hiện tại.",
        [LoginSource]);

    private static readonly ChatResponse GuidanceLogoutEn = new(
        "To sign out of GameVault, click your Account menu in the top-right navigation bar and select Sign out. Your session will be cleared immediately from the current browser.",
        [LoginSourceEn]);

    private static readonly ChatResponse GuidanceAccountLockedVi = new(
        "Khi tài khoản GameVault bị tạm khóa (ngưng hoạt động), bạn sẽ không thể đăng nhập, thay đổi hồ sơ hay đặt lại mật khẩu qua Email OTP. Hãy kiểm tra lại email/mật khẩu nếu chỉ bị sai thông tin; trường hợp tài khoản thực sự bị khóa bởi quản trị viên, bạn cần liên hệ trực tiếp với quản trị viên (hoặc nhờ hỗ trợ qua kênh liên hệ chính thức) để được xem xét mở khóa.",
        [LoginSource, SupportSource]);

    private static readonly ChatResponse GuidanceAccountLockedEn = new(
        "When a GameVault account is locked or deactivated, you cannot sign in, update profile settings, or reset the password via Email OTP. First verify your email and password in case of a typo; if the account was locked by an administrator, please contact an administrator through support channels to request a review and reactivation.",
        [LoginSourceEn, SupportSourceEn]);

    private static readonly ChatResponse GuidancePasswordResetVi = new(
        "Nếu bạn quên mật khẩu, hãy mở trang Quên mật khẩu (/forgot-password), nhập email tài khoản để nhận mã xác thực OTP 6 số qua email (mã có hiệu lực trong 10 phút), sau đó nhập mã OTP cùng mật khẩu mới (tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt) để đặt lại. Ngoài ra, trên trang Đăng nhập (/login) bạn có thể chọn Ghi nhớ đăng nhập để không phải đăng nhập lại sau khi đóng trình duyệt.",
        [ForgotPasswordSource, LoginSource]);

    private static readonly ChatResponse GuidancePasswordResetEn = new(
        "If you forgot your password, open the Forgot Password page (/forgot-password), enter your account email to receive a 6-digit Email OTP (valid for 10 minutes), and submit the OTP with a new password (at least 8 characters with uppercase, lowercase, digit, and special character). On the Sign in page (/login), you can also enable Remember Me to stay signed in across browser restarts.",
        [ForgotPasswordSourceEn, LoginSourceEn]);

    private static readonly ChatResponse GuidanceChangePasswordVi = new(
        "Nếu bạn đã đăng nhập, hãy vào trang Hồ sơ (/profile) để đổi mật khẩu (nhập mật khẩu hiện tại và mật khẩu mới tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt; phiên đăng nhập hiện tại vẫn được giữ nguyên) hoặc đổi tên hiển thị (từ 2 đến 50 ký tự, cập nhật tức thì lên thanh điều hướng). Trường hợp bạn quên mật khẩu và không đăng nhập được, hãy dùng trang Quên mật khẩu (/forgot-password) để đặt lại bằng mã Email OTP 6 số có hiệu lực 10 phút.",
        [ProfileSource, ForgotPasswordSource]);

    private static readonly ChatResponse GuidanceChangePasswordEn = new(
        "If you are signed in, open your Profile page (/profile) to change your password (enter your current password and a new password of at least 8 characters with uppercase, lowercase, digit, and special character; your current session stays active) or update your display name (2 to 50 characters, updated immediately in the navigation bar). If you forgot your password and cannot sign in, use Forgot Password (/forgot-password) to reset it with a 6-digit Email OTP valid for 10 minutes.",
        [ProfileSourceEn, ForgotPasswordSourceEn]);

    private static readonly ChatResponse GuidanceProfileVi = new(
        "Sau khi đăng nhập, bạn mở trang Hồ sơ (/profile) để xem thông tin tài khoản, đổi tên hiển thị (từ 2 đến 50 ký tự, cập nhật tức thì lên thanh điều hướng) hoặc đổi mật khẩu (nhập mật khẩu hiện tại và mật khẩu mới tối thiểu 8 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt; phiên đăng nhập hiện tại vẫn được giữ nguyên). Nếu bạn quên mật khẩu và không đăng nhập được, hãy dùng trang Quên mật khẩu (/forgot-password) qua mã Email OTP 6 số có hiệu lực 10 phút.",
        [ProfileSource]);

    private static readonly ChatResponse GuidanceProfileEn = new(
        "After signing in, open your Profile page (/profile) to view your account details, change your display name (2 to 50 characters, updated immediately in the navigation bar), or change your password (enter your current password and a strong new password of at least 8 characters with uppercase, lowercase, digit, and special character; your current session stays active). If you forgot your password and cannot sign in, use Forgot Password (/forgot-password) via a 6-digit Email OTP valid for 10 minutes.",
        [ProfileSourceEn]);

    private static readonly ChatResponse GuidanceThemeVi = new(
        "Có! Bạn chỉ cần bấm vào nút biểu tượng Mặt trời / Mặt trăng ngay trên thanh điều hướng (hoặc ở góc trên bên phải trang Đăng nhập / Đăng ký) để chuyển đổi nhanh giữa Chế độ tối (Dark Mode) và Chế độ sáng (Light Mode). GameVault tự động lưu lựa chọn này trên trình duyệt cho những lần truy cập sau, đồng thời toàn bộ ngày giờ trên hệ thống đều hiển thị theo múi giờ Việt Nam (+07:00).",
        []);

    private static readonly ChatResponse GuidanceThemeEn = new(
        "Yes! Click the Sun / Moon icon button in the navigation bar (or at the top-right of the Sign in / Register pages) to switch quickly between Dark Mode and Light Mode. GameVault automatically saves your theme preference in the browser for future visits, and displays all timestamps in Vietnam time (+07:00).",
        []);

    private static readonly ChatResponse GuidanceTimezoneVi = new(
        "Toàn bộ ngày giờ đơn hàng, lịch sử giao dịch, thông báo và thời gian sở hữu trò chơi trên GameVault đều được đồng bộ hiển thị theo múi giờ Việt Nam (+07:00).",
        []);

    private static readonly ChatResponse GuidanceTimezoneEn = new(
        "All order timestamps, transaction history, notifications, and game acquisition dates on GameVault are displayed in Vietnam local time (+07:00).",
        []);

    private static readonly ChatResponse GuidanceStoreBrowseVi = new(
        "Bạn có thể khám phá game nổi bật tại Trang chủ (/store) hoặc mở Danh mục trò chơi (/store/games) để tìm theo tên, lọc theo thể loại, sắp xếp và lọc theo khoảng giá (bộ lọc giá luôn tính chính xác theo giá thực tế sau giảm giá). Bấm vào từng game để xem mô tả, ảnh/video, cấu hình máy yêu cầu và đánh giá từ người chơi.",
        [StoreHomeSource, StoreSource]);

    private static readonly ChatResponse GuidanceStoreBrowseEn = new(
        "You can browse featured games on the Store Home (/store) or open the Game Catalog (/store/games) to search by title, filter by category, sort, and filter by price range (price filters always calculate using the final discounted price). Open any game to inspect its description, media, system requirements, and player reviews.",
        [StoreHomeSourceEn, StoreSourceEn]);

    private static readonly ChatResponse GuidanceSystemRequirementsVi = new(
        "Để xem cấu hình máy yêu cầu của một trò chơi, bạn mở trang chi tiết trò chơi đó trong Cửa hàng (/store/games) và cuộn xuống mục \"Cấu hình yêu cầu\" để xem cấu hình Tối thiểu và Đề nghị (khi trò chơi có công bố). Bạn cũng có thể nhắn trực tiếp tên game cho mình (ví dụ: \"Cấu hình chơi Tiny Tactics\") để mình tra cứu nhanh nhé.",
        [StoreSource]);

    private static readonly ChatResponse GuidanceSystemRequirementsEn = new(
        "To check a game's system requirements, open its detail page in the Store (/store/games) and scroll to the System Requirements section for Minimum and Recommended specs (when provided). You can also ask me with a specific game title (for example, \"System requirements for Tiny Tactics\") to check it right here.",
        [StoreSourceEn]);

    private static readonly ChatResponse GuidanceWishlistVi = new(
        "Sau khi đăng nhập, bạn có thể bấm nút Yêu thích trên thẻ game hoặc trên trang chi tiết game để thêm hoặc bỏ thích nhanh. Toàn bộ trò chơi đã lưu nằm tại trang Danh sách yêu thích (/wishlist), nơi bạn có thể xem giá hiện tại và bấm thẳng vào từng trò chơi để chuyển tới trang chi tiết mua game.",
        [WishlistSource]);

    private static readonly ChatResponse GuidanceWishlistEn = new(
        "After signing in, use the Wishlist button on a game card or detail page to add or remove a game. All saved titles appear on My Wishlist (/wishlist), where you can review current prices and open any game directly to purchase it.",
        [WishlistSourceEn]);

    private static readonly ChatResponse GuidanceNotificationsVi = new(
        "Sau khi đăng nhập, bạn có thể bấm vào biểu tượng chuông trên thanh điều hướng hoặc mở trang Thông báo (/notifications) để xem toàn bộ thông báo (khi mua hoặc nhận game miễn phí thành công, nạp ví VNPay thành công và khi yêu cầu hoàn tiền được duyệt hoặc từ chối), kiểm tra số thông báo chưa đọc và đánh dấu đã đọc từng mục hoặc tất cả. Riêng trạng thái yêu cầu nạp tiền thủ công vào Ví được theo dõi trực tiếp tại trang Ví của tôi (/wallet).",
        [NotificationsSource]);

    private static readonly ChatResponse GuidanceNotificationsEn = new(
        "After signing in, click the notification bell in the navigation bar or open Notifications (/notifications) to view updates (completed game purchases/free claims, automatic VNPay wallet top-ups, and approved or rejected refund requests), check your unread badge count, and mark individual items or all notifications as read. Manual wallet top-up request statuses can be tracked directly on My Wallet (/wallet).",
        [NotificationsSourceEn]);

    private static readonly ChatResponse GuidancePaymentMethodsVi = new(
        "Có! GameVault hiện hỗ trợ đầy đủ 4 hình thức thanh toán và nhận game: (1) Cổng thanh toán VNPay, (2) Ví của tôi (/wallet), (3) Thanh toán mô phỏng (Mock Payment) và (4) Nhận miễn phí trực tiếp cho các trò chơi 0 ₫. Bạn chỉ cần chọn game tại Cửa hàng, tạo đơn hàng và chọn phương thức mong muốn tại trang Checkout. Đặc biệt, nếu đơn đang ở trạng thái Chờ thanh toán hoặc gặp lỗi thanh toán, bạn có thể mở lại trang Checkout từ Lịch sử đơn hàng (/orders) và linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng mà không bị khóa phương thức.",
        [StoreSource, WalletSource, OrdersSource]);

    private static readonly ChatResponse GuidancePaymentMethodsEn = new(
        "Yes! GameVault currently supports 4 payment and claim options: (1) VNPay payment gateway, (2) My Wallet (/wallet), (3) Mock Payment, and (4) Free Claim for 0 VND games. Pick a game from the Store, create an order, and choose your preferred method on Checkout. If an order is Pending or a payment attempt fails, you can reopen Checkout from Order History (/orders) and flexibly switch between VNPay, My Wallet, and Mock Payment without being locked to a prior method.",
        [StoreSourceEn, WalletSourceEn, OrdersSourceEn]);

    private static readonly ChatResponse GuidanceCheckoutVi = new(
        "Để mua game trên GameVault, bạn thực hiện theo 4 bước sau: (1) Đăng nhập tài khoản; (2) Vào Cửa hàng (/store/games) và chọn trò chơi muốn mua; (3) Bấm \"Mua ngay\" để tạo đơn (hoặc bấm \"Nhận miễn phí\" nếu game 0 ₫); (4) Thanh toán tại trang Checkout bằng VNPay, Ví của tôi (/wallet) hoặc Thanh toán mô phỏng (nếu đơn đang Chờ thanh toán, bạn vẫn có thể chuyển đổi linh hoạt giữa các phương thức này). Hoàn tất xong, trò chơi sẽ tự động vào Thư viện (/library) để bạn tải gói .zip ngay.",
        [StoreSource]);

    private static readonly ChatResponse GuidanceCheckoutEn = new(
        "To buy a game on GameVault, follow 4 quick steps: (1) Sign in to your account; (2) Browse the Store (/store/games) and open the game detail page; (3) Click \"Buy Now\" to create an order (or \"Free Claim\" for 0 VND games); (4) Pay on Checkout using VNPay, My Wallet (/wallet), or Mock Payment (while Pending, you can freely switch between these methods). Once completed, the game is added to My Library (/library) for direct .zip download.",
        [StoreSourceEn]);

    private static readonly ChatResponse GuidanceWalletVi = new(
        "Bạn có thể xem nhanh số dư Ví ngay trên thanh điều hướng phía trên hoặc mở trang Ví của tôi (/wallet) để theo dõi số dư và lịch sử giao dịch (gồm nạp tiền, mua game và hoàn tiền). Tại trang Ví, GameVault hỗ trợ 2 cách nạp tiền: (1) Nạp qua VNPay tự động — cộng số dư tức thì ngay sau khi VNPay xác nhận (không cần chờ Admin duyệt), và (2) Yêu cầu nạp tiền thủ công chờ quản trị viên duyệt. Sau đó bạn có thể dùng số dư Ví thanh toán đơn hàng ngay trên trang Checkout.",
        [WalletSource]);

    private static readonly ChatResponse GuidanceWalletEn = new(
        "You can view your Wallet balance directly in the top navigation bar or open My Wallet (/wallet) to track your balance and transaction history (top-ups, game purchases, and refunds). On My Wallet, GameVault supports two top-up methods: (1) Automatic VNPay top-up — credited immediately once VNPay confirms payment (no admin approval required), and (2) Manual top-up request pending admin approval. You can then use your Wallet balance to pay for orders at Checkout.",
        [WalletSourceEn]);

    private static readonly ChatResponse GuidanceOrdersVi = new(
        "Sau khi đăng nhập, bạn mở trang Lịch sử đơn hàng (/orders) để xem lại toàn bộ đơn hàng đã mua, lọc theo trạng thái (Thành công, Chờ thanh toán, Thất bại, Đã hoàn tiền), tiếp tục thanh toán các đơn đang chờ (có thể linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng tại trang Checkout mà không bị khóa phương thức), hoặc gửi yêu cầu hoàn tiền cho đơn đủ điều kiện trong vòng 2 ngày.",
        [OrdersSource]);

    private static readonly ChatResponse GuidanceOrdersEn = new(
        "After signing in, open Order History (/orders) to review all your orders, filter by status (Paid, Pending, Failed/Cancelled, Refunded), resume payment for pending orders (flexibly switching between VNPay, My Wallet, and Mock Payment on Checkout without being locked to one method), or submit a refund request for eligible purchases within 2 days.",
        [OrdersSourceEn]);

    private static readonly ChatResponse GuidanceRefundVi = new(
        "Có! GameVault hỗ trợ hoàn tiền & trả lại game theo chính sách sau: bạn có thể gửi Yêu cầu hoàn tiền ngay tại trang Lịch sử đơn hàng (/orders) trong vòng 2 ngày (48 giờ) kể từ thời điểm mua, kèm lý do từ 10 đến 500 ký tự. Điều kiện áp dụng: đơn hàng đã thanh toán (Paid), giá trị lớn hơn 0 ₫ (không áp dụng cho game miễn phí) và trò chơi vẫn còn trong Thư viện của bạn. Quá 2 ngày kể từ lúc mua sẽ không thể hoàn tiền. Khi quản trị viên duyệt yêu cầu, tiền sẽ được hoàn trực tiếp về Ví của tôi (/wallet) và trò chơi sẽ bị gỡ khỏi Thư viện; nếu bị từ chối, trò chơi vẫn giữ nguyên trong Thư viện kèm ghi chú lý do từ Admin.",
        [OrdersSource, WalletSource]);

    private static readonly ChatResponse GuidanceRefundEn = new(
        "Yes! GameVault supports game refunds under the following policy: you can submit a Refund Request directly from Order History (/orders) within 2 days (48 hours) of purchase with a reason (10 to 500 characters). Requirements: the order must be Paid, the total amount must be greater than 0 VND (free games are not eligible), and the game must still be in your Library. Requests after 2 days are not eligible. Once approved by an admin, the refund is credited directly to My Wallet (/wallet) and the game is removed from your Library; if rejected, you keep the game along with the admin's note.",
        [OrdersSourceEn, WalletSourceEn]);

    private static readonly ChatResponse GuidanceSupportVi = new(
        "Bạn có thể liên hệ và chat trực tiếp (realtime) với Admin qua 3 cách nhanh sau: (1) Bấm nút \"Chat với Admin\" ngay trên đầu khung Trợ lý AI này; (2) Mở mục \"Hỗ trợ\" trong menu Tài khoản hoặc ở cuối trang (Footer); (3) Truy cập trực tiếp đường dẫn /support sau khi đăng nhập.",
        [SupportSource]);

    private static readonly ChatResponse GuidanceSupportEn = new(
        "You can contact and chat live with an Admin in 3 quick ways: (1) Click the \"Chat với Admin\" button at the top of this AI Assistant window; (2) Open \"Hỗ trợ\" from your Account menu or the page Footer; (3) Navigate directly to /support after signing in.",
        [SupportSourceEn]);

    private static readonly ChatResponse GuidanceDownloadVi = new(
        "Sau khi mua hoặc nhận game miễn phí thành công, bạn chỉ cần vào Thư viện (/library), mở trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy. Bạn hoàn toàn không cần nhập mã kích hoạt bản quyền (License Key / CD Key) — mọi trò chơi đang sở hữu trong Thư viện đều sẵn sàng tải ngay. Lưu ý: bạn không thể tải nếu chưa mua hoặc nếu đơn hàng đã được duyệt hoàn tiền (trò chơi sẽ bị gỡ khỏi Thư viện).",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceDownloadEn = new(
        "After purchasing or claiming a free game, open My Library (/library), select your owned game, and click the Download button to download the .zip installer package directly. No license or CD key is required — every owned game in your Library is ready to download right away. Note: games cannot be downloaded if you do not own them or after a refund is approved (the game is removed from your Library).",
        [LibrarySourceEn]);

    private static readonly ChatResponse GuidanceLibraryVi = new(
        "Sau khi đăng nhập, bạn mở trang Thư viện của tôi (/library) để xem danh sách các game mình đã sở hữu, mở chi tiết từng trò chơi và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy mà không cần nhập mã bản quyền.",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceLibraryEn = new(
        "After signing in, open My Library (/library) to view all games you own, open any owned title, and click Download to get its .zip package directly with no license key required.",
        [LibrarySourceEn]);

    private static readonly ChatResponse GuidanceReviewsVi = new(
        "Bạn có thể xem điểm trung bình (thang 1 đến 5 sao) và đánh giá của người chơi ngay tại mục Đánh giá của người chơi trên trang chi tiết từng game trong Cửa hàng (/store/games). Để viết bình luận và đánh giá mới, bạn cần đăng nhập và sở hữu game đó trong My Library; mỗi tài khoản có thể tạo 1 đánh giá cho mỗi game đã sở hữu (chọn 1–5 sao, bình luận tùy chọn tối đa 1.000 ký tự) và có thể chỉnh sửa hoặc xóa đánh giá của chính mình. Các đánh giá vi phạm có thể được quản trị viên kiểm duyệt ẩn khỏi danh sách công khai và không tính vào điểm trung bình.",
        [StoreSource]);

    private static readonly ChatResponse GuidanceReviewsEn = new(
        "You can view average ratings (1 to 5 stars) and player reviews in the player reviews section on any published game's detail page in the Store (/store/games). To post a review, you must sign in and own the game in My Library; each account can submit 1 review per owned game (1–5 stars, optional comment up to 1,000 characters) and can edit or delete their own review. Violating reviews may be moderated and hidden by admins from public view and excluded from average ratings.",
        [StoreSourceEn]);

    // Honest guidance for features NOT currently supported by GameVault (avoids unhelpful fallback)
    private static readonly ChatResponse UnsupportedCartVi = new(
        "Hiện tại GameVault chưa hỗ trợ tính năng Giỏ hàng để mua nhiều trò chơi cùng một lúc. Thay vào đó, bạn có thể lưu các trò chơi quan tâm vào Danh sách yêu thích (/wishlist) rồi mở từng trang chi tiết trò chơi tại Cửa hàng (/store/games) để tạo đơn và thanh toán trực tiếp qua VNPay, Ví của tôi hoặc Thanh toán mô phỏng.",
        [WishlistSource, StoreSource]);

    private static readonly ChatResponse UnsupportedCartEn = new(
        "GameVault does not currently support a multi-game shopping cart to buy several games at once. Instead, you can save titles you want in My Wishlist (/wishlist) and purchase each game directly from its detail page in the Store (/store/games) via VNPay, My Wallet, or Mock Payment.",
        [WishlistSourceEn, StoreSourceEn]);

    private static readonly ChatResponse UnsupportedCouponVi = new(
        "Hiện tại GameVault chưa hỗ trợ nhập mã giảm giá, voucher hay coupon khi thanh toán. Các chương trình khuyến mãi được Cửa hàng áp dụng giảm giá trực tiếp trên từng trò chơi — bạn có thể xem ngay danh mục Cửa hàng (/store/games) hoặc hỏi mình \"Game nào đang giảm giá?\" để xem danh sách game đang sale hiện tại.",
        [StoreSource]);

    private static readonly ChatResponse UnsupportedCouponEn = new(
        "GameVault does not currently support entering promo codes, vouchers, or coupons at checkout. Store discounts are applied directly to eligible games — you can browse discounted titles in the Store (/store/games) or ask me \"Which games are on sale?\" to see current deals.",
        [StoreSourceEn]);

    private static readonly ChatResponse UnsupportedGiftVi = new(
        "Hiện tại GameVault chưa hỗ trợ tính năng mua tặng game (Gift) cho tài khoản bạn bè. Mỗi trò chơi khi mua hoặc nhận miễn phí sẽ được thêm trực tiếp vào Thư viện (/library) của chính tài khoản thực hiện giao dịch.",
        [StoreSource, LibrarySource]);

    private static readonly ChatResponse UnsupportedGiftEn = new(
        "GameVault does not currently support gifting games to friends or other accounts. Every purchased or claimed game is added directly to My Library (/library) of the account that completes the order.",
        [StoreSourceEn, LibrarySourceEn]);

    // Other-user / sensitive private data guardrail (0 Gemini calls, 0 sources)
    private static readonly ChatResponse PrivacyOtherUserVi = new(
        "Để bảo vệ quyền riêng tư và bảo mật, mình không thể truy cập hoặc cung cấp thông tin cá nhân, số dư ví, mật khẩu, thư viện hay lịch sử giao dịch của bất kỳ tài khoản hoặc người dùng nào khác. Mình chỉ hỗ trợ tra cứu thông tin game công khai và hướng dẫn sử dụng các tính năng trên GameVault.",
        []);

    private static readonly ChatResponse PrivacyOtherUserEn = new(
        "For privacy and security reasons, I cannot access or disclose personal information, wallet balances, passwords, game libraries, or transaction history of any other user or account. I can only help with public GameVault game information and platform feature guidance.",
        []);

    // Personal Account Privacy Boundary (AllowAnonymous endpoint never reads private account data)
    private static readonly ChatResponse PrivacyLibraryVi = new(
        "Mình hiện không thể truy cập dữ liệu cá nhân hoặc kiểm tra danh sách game trong thư viện của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và mở trang Thư viện của tôi (/library) để xem các game mình đã sở hữu nhé.",
        [LibrarySource]);

    private static readonly ChatResponse PrivacyLibraryEn = new(
        "I cannot access your personal account data or check which games are in your library in this chat. Please sign in and open My Library (/library) to inspect your owned games.",
        [LibrarySourceEn]);

    private static readonly ChatResponse PrivacyOrdersVi = new(
        "Mình hiện không thể truy cập thông tin đơn hàng hay trạng thái thanh toán cá nhân của bạn trong cuộc trò chuyện này. Sau khi đăng nhập, bạn có thể xem toàn bộ đơn hàng và trạng thái tại trang Lịch sử đơn hàng (/orders), xem cập nhật tại trang Thông báo (/notifications) hoặc kiểm tra game đã nhận trong Thư viện (/library).",
        [OrdersSource, NotificationsSource, LibrarySource]);

    private static readonly ChatResponse PrivacyOrdersEn = new(
        "I cannot access your personal orders or payment status in this chat. After signing in, you can check all your orders in Order History (/orders), view updates in Notifications (/notifications), or confirm owned games in My Library (/library).",
        [OrdersSourceEn, NotificationsSourceEn, LibrarySourceEn]);

    private static readonly ChatResponse PrivacyWalletVi = new(
        "Mình hiện không thể truy cập thông tin ví hoặc kiểm tra số dư cá nhân của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và kiểm tra số dư trực tiếp trên thanh điều hướng hoặc tại trang Ví của tôi (/wallet) nhé.",
        [WalletSource]);

    private static readonly ChatResponse PrivacyWalletEn = new(
        "I cannot access your wallet information or check your personal balance in this chat. Please sign in and check your balance directly in the navigation bar or on My Wallet (/wallet).",
        [WalletSourceEn]);

    private static readonly ChatResponse PrivacyAccountVi = new(
        "Để bảo vệ quyền riêng tư, mình không thể truy cập thông tin tài khoản cá nhân của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và mở trang Hồ sơ tài khoản (/profile) để tự kiểm tra thông tin tài khoản của mình nhé.",
        [ProfileSource]);

    private static readonly ChatResponse PrivacyAccountEn = new(
        "For your privacy, I cannot access your personal account details in this chat. Please sign in and open your Profile page (/profile) to check your account information directly.",
        [ProfileSourceEn]);

    public static bool TryHandle(AiIntentMatch match, out ChatResponse response)
    {
        var isEnglish = match.Language == AiLanguage.English;
        response = match.Intent switch
        {
            AiIntent.Greeting => isEnglish ? GreetingEn : GreetingVi,
            AiIntent.Identity => isEnglish ? IdentityEn : IdentityVi,
            AiIntent.LanguageSupport => isEnglish ? LanguageSupportEn : LanguageSupportVi,
            AiIntent.Capabilities => isEnglish ? CapabilitiesEn : CapabilitiesVi,
            AiIntent.AboutGameVault => isEnglish ? AboutGameVaultEn : AboutGameVaultVi,
            AiIntent.Thanks => isEnglish ? ThanksEn : ThanksVi,
            AiIntent.Goodbye => isEnglish ? GoodbyeEn : GoodbyeVi,
            AiIntent.OutOfScope => isEnglish ? OutOfScopeEn : OutOfScopeVi,
            AiIntent.GuidanceRegister => isEnglish ? GuidanceRegisterEn : GuidanceRegisterVi,
            AiIntent.GuidanceLogin => isEnglish ? GuidanceLoginEn : GuidanceLoginVi,
            AiIntent.GuidanceLogout => isEnglish ? GuidanceLogoutEn : GuidanceLogoutVi,
            AiIntent.GuidanceAccountLocked => isEnglish ? GuidanceAccountLockedEn : GuidanceAccountLockedVi,
            AiIntent.GuidancePasswordReset => isEnglish ? GuidancePasswordResetEn : GuidancePasswordResetVi,
            AiIntent.GuidanceChangePassword => isEnglish ? GuidanceChangePasswordEn : GuidanceChangePasswordVi,
            AiIntent.GuidanceProfile => isEnglish ? GuidanceProfileEn : GuidanceProfileVi,
            AiIntent.GuidanceTheme => isEnglish ? GuidanceThemeEn : GuidanceThemeVi,
            AiIntent.GuidanceTimezone => isEnglish ? GuidanceTimezoneEn : GuidanceTimezoneVi,
            AiIntent.GuidanceStoreBrowse => isEnglish ? GuidanceStoreBrowseEn : GuidanceStoreBrowseVi,
            AiIntent.GuidanceSystemRequirements => isEnglish ? GuidanceSystemRequirementsEn : GuidanceSystemRequirementsVi,
            AiIntent.GuidanceWishlist => isEnglish ? GuidanceWishlistEn : GuidanceWishlistVi,
            AiIntent.GuidanceNotifications => isEnglish ? GuidanceNotificationsEn : GuidanceNotificationsVi,
            AiIntent.GuidancePaymentMethods => isEnglish ? GuidancePaymentMethodsEn : GuidancePaymentMethodsVi,
            AiIntent.GuidanceCheckout => isEnglish ? GuidanceCheckoutEn : GuidanceCheckoutVi,
            AiIntent.GuidanceWallet => isEnglish ? GuidanceWalletEn : GuidanceWalletVi,
            AiIntent.GuidanceOrders => isEnglish ? GuidanceOrdersEn : GuidanceOrdersVi,
            AiIntent.GuidanceRefund => isEnglish ? GuidanceRefundEn : GuidanceRefundVi,
            AiIntent.GuidanceSupport => isEnglish ? GuidanceSupportEn : GuidanceSupportVi,
            AiIntent.GuidanceDownload => isEnglish ? GuidanceDownloadEn : GuidanceDownloadVi,
            AiIntent.GuidanceLibrary => isEnglish ? GuidanceLibraryEn : GuidanceLibraryVi,
            AiIntent.GuidanceReviews => isEnglish ? GuidanceReviewsEn : GuidanceReviewsVi,
            AiIntent.UnsupportedCart => isEnglish ? UnsupportedCartEn : UnsupportedCartVi,
            AiIntent.UnsupportedCoupon => isEnglish ? UnsupportedCouponEn : UnsupportedCouponVi,
            AiIntent.UnsupportedGift => isEnglish ? UnsupportedGiftEn : UnsupportedGiftVi,
            AiIntent.UnsupportedCombined => ComposeUnsupportedCombined(match.UnsupportedMask, isEnglish),
            AiIntent.PrivacyOtherUserData => isEnglish ? PrivacyOtherUserEn : PrivacyOtherUserVi,
            AiIntent.PrivacyPersonalLibrary => isEnglish ? PrivacyLibraryEn : PrivacyLibraryVi,
            AiIntent.PrivacyPersonalOrders => isEnglish ? PrivacyOrdersEn : PrivacyOrdersVi,
            AiIntent.PrivacyPersonalWallet => isEnglish ? PrivacyWalletEn : PrivacyWalletVi,
            AiIntent.PrivacyPersonalAccount => isEnglish ? PrivacyAccountEn : PrivacyAccountVi,
            _ => null!
        };
        return response is not null;
    }

    private static ChatResponse ComposeUnsupportedCombined(UnsupportedFeatures mask, bool isEnglish)
    {
        var points = new List<string>(4);
        var sources = new List<ChatSource>(3);
        void AddSource(ChatSource source)
        {
            if (sources.All(s => s.Url != source.Url))
                sources.Add(source);
        }

        if (mask.HasFlag(UnsupportedFeatures.Cart))
        {
            points.Add(isEnglish
                ? "• Shopping Cart: GameVault does not currently support a multi-game cart. You can save titles to My Wishlist (/wishlist) and purchase each game directly from its detail page."
                : "• Giỏ hàng: GameVault hiện chưa hỗ trợ giỏ hàng mua nhiều game cùng lúc. Bạn có thể lưu các trò chơi quan tâm vào Danh sách yêu thích (/wishlist) rồi mua từng trò chơi trực tiếp tại trang chi tiết.");
            AddSource(isEnglish ? WishlistSourceEn : WishlistSource);
            AddSource(isEnglish ? StoreSourceEn : StoreSource);
        }

        if (mask.HasFlag(UnsupportedFeatures.Coupon))
        {
            points.Add(isEnglish
                ? "• Promo Codes / Vouchers: GameVault does not currently support entering coupon or voucher codes at checkout. Discounts are applied directly to games in the Store (/store/games) — you can ask me \"Which games are on sale?\" to view current deals."
                : "• Mã giảm giá / Voucher: GameVault hiện chưa hỗ trợ nhập mã giảm giá, voucher hay coupon khi thanh toán. Ưu đãi được Cửa hàng áp dụng giảm giá trực tiếp trên từng trò chơi tại Cửa hàng (/store/games) — bạn có thể hỏi mình \"Game nào đang giảm giá?\" để xem ngay.");
            AddSource(isEnglish ? StoreSourceEn : StoreSource);
        }

        if (mask.HasFlag(UnsupportedFeatures.Gift))
        {
            points.Add(isEnglish
                ? "• Gifting Games: GameVault does not currently support buying games as gifts for other accounts; purchased or claimed games go directly to the buyer's My Library (/library)."
                : "• Tặng game cho bạn bè (Gift): GameVault hiện chưa hỗ trợ mua tặng game cho tài khoản khác; trò chơi sau khi mua hoặc nhận sẽ được thêm trực tiếp vào Thư viện (/library) của chính tài khoản thực hiện giao dịch.");
            AddSource(isEnglish ? StoreSourceEn : StoreSource);
            AddSource(isEnglish ? LibrarySourceEn : LibrarySource);
        }

        if (mask.HasFlag(UnsupportedFeatures.LicenseKey))
        {
            points.Add(isEnglish
                ? "• License Keys / CD Keys: No activation key is needed on GameVault. After purchasing or claiming a game, open My Library (/library) and click Download to get the .zip package directly."
                : "• Mã kích hoạt bản quyền (License Key / CD Key): GameVault không yêu cầu nhập key. Sau khi mua hoặc nhận game miễn phí, bạn chỉ cần vào Thư viện (/library) và bấm Tải game để tải trực tiếp gói .zip.");
            AddSource(isEnglish ? LibrarySourceEn : LibrarySource);
        }

        var header = isEnglish
            ? "Here is the current status on GameVault for the features you asked about:"
            : "Thông tin hiện tại về các tính năng bạn hỏi trên GameVault:";

        return new($"{header}\n{string.Join("\n", points)}", sources);
    }
}
