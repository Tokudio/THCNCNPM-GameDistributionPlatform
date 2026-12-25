using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal static class AiConversationHandler
{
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

    private static readonly ChatResponse CapabilitiesVi = new(
        "Mình có thể giúp bạn khám phá các game đang có trên GameVault, so sánh giá và thông tin game theo dữ liệu hiện tại, và hướng dẫn sử dụng các chức năng được hỗ trợ của nền tảng (như đăng ký, đăng nhập, đổi tên hiển thị & đổi mật khẩu tại Hồ sơ, quên mật khẩu OTP, thanh toán VNPay/Ví/Mô phỏng, Ví cá nhân & nạp tiền, Lịch sử đơn hàng, chính sách hoàn tiền trong 2 ngày, tải trực tiếp gói .zip trong Thư viện, Wishlist, thông báo, đánh giá game, chế độ giao diện Sáng/Tối và chat hỗ trợ trực tiếp với Admin). Bạn muốn tìm hiểu nội dung nào?",
        []);

    private static readonly ChatResponse CapabilitiesEn = new(
        "I can help you discover games available on GameVault, compare titles and live pricing, and guide you through supported platform features (such as registration, sign-in, updating display name & password on Profile, Email OTP password reset, VNPay/Wallet/Mock checkout, Wallet top-ups, Order History, 2-day refund requests, direct .zip game downloads in My Library, Wishlist, Notifications, reviews, Dark/Light Mode, and live Admin support chat). What would you like to explore?",
        []);

    private static readonly ChatResponse AboutGameVaultVi = new(
        "GameVault là nền tảng phân phối game trực tuyến giúp bạn khám phá danh mục game theo thể loại và khoảng giá sau giảm, xem mô tả và đánh giá công khai, lưu Wishlist, nhận game miễn phí hoặc mua game qua VNPay / Ví của tôi / Thanh toán mô phỏng, quản lý và tải trực tiếp gói cài đặt .zip trong My Library, cập nhật Hồ sơ cá nhân, chuyển đổi Chế độ Sáng/Tối, theo dõi Lịch sử đơn hàng, yêu cầu hoàn tiền trong 2 ngày và chat hỗ trợ trực tiếp với Admin. Bạn muốn tìm game hay xem hướng dẫn sử dụng GameVault?",
        []);

    private static readonly ChatResponse AboutGameVaultEn = new(
        "GameVault is an online game distribution platform where you can browse games by category and final discounted price, view public game descriptions and reviews, save titles to your Wishlist, claim free games or purchase games via VNPay, Wallet, or Mock Payment, manage and directly download .zip packages in My Library, manage your Profile, switch between Dark and Light Mode, track Order History, request refunds within 2 days, and chat live with Admin support. Would you like to discover games or get help using GameVault?",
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
        "Để đăng ký tài khoản GameVault, bạn mở trang Đăng ký (/register), nhập tên hiển thị, email và mật khẩu rồi gửi biểu mẫu. Sau khi tạo tài khoản thành công, bạn có thể chuyển sang trang Đăng nhập (/login).",
        [RegisterSource]);

    private static readonly ChatResponse GuidanceRegisterEn = new(
        "To register a GameVault account, open the Register page (/register), fill in your display name, email, and password, and submit the form. Once registered, open the Sign in page (/login) to log in.",
        [RegisterSource]);

    private static readonly ChatResponse GuidanceLoginVi = new(
        "Để đăng nhập vào GameVault, bạn mở trang Đăng nhập (/login) và nhập email cùng mật khẩu tài khoản. Bạn có thể tích chọn Ghi nhớ đăng nhập (Remember Me) để duy trì phiên lâu hơn, hoặc dùng chức năng Quên mật khẩu (/forgot-password) nếu cần khôi phục qua Email OTP 6 số.",
        [LoginSource]);

    private static readonly ChatResponse GuidanceLoginEn = new(
        "To sign in to GameVault, open the Sign in page (/login) and enter your email and password. You can check Remember Me to keep your session signed in longer, or use Forgot Password (/forgot-password) to recover access via a 6-digit Email OTP.",
        [LoginSource]);

    private static readonly ChatResponse GuidancePasswordResetVi = new(
        "Nếu bạn quên mật khẩu, hãy mở trang Quên mật khẩu (/forgot-password), nhập email tài khoản để nhận mã xác thực OTP 6 số qua email (mã có hiệu lực trong 10 phút), sau đó nhập mã OTP cùng mật khẩu mới để đặt lại. Ngoài ra, trên trang Đăng nhập (/login) bạn có thể chọn Ghi nhớ đăng nhập để không phải đăng nhập lại sau khi đóng trình duyệt.",
        [ForgotPasswordSource, LoginSource]);

    private static readonly ChatResponse GuidancePasswordResetEn = new(
        "If you forgot your password, open the Forgot Password page (/forgot-password), enter your account email to receive a 6-digit Email OTP (valid for 10 minutes), and submit the OTP with your new password. On the Sign in page (/login), you can also enable Remember Me to stay signed in across browser restarts.",
        [ForgotPasswordSource, LoginSource]);

    private static readonly ChatResponse GuidanceChangePasswordVi = new(
        "Nếu bạn đã đăng nhập, hãy vào trang Hồ sơ (/profile) để đổi mật khẩu (nhập mật khẩu hiện tại và mật khẩu mới đạt yêu cầu bảo mật; phiên đăng nhập hiện tại vẫn được giữ nguyên) hoặc đổi tên hiển thị (từ 2 đến 50 ký tự, cập nhật tức thì lên thanh điều hướng). Trường hợp bạn quên mật khẩu và không đăng nhập được, hãy dùng trang Quên mật khẩu (/forgot-password) để đặt lại bằng mã Email OTP 6 số có hiệu lực 10 phút.",
        [ProfileSource, ForgotPasswordSource]);

    private static readonly ChatResponse GuidanceChangePasswordEn = new(
        "If you are signed in, open your Profile page (/profile) to change your password (enter your current password and a strong new password; your current session stays active) or update your display name (2 to 50 characters, updated immediately in the navigation bar). If you forgot your password and cannot sign in, use Forgot Password (/forgot-password) to reset it with a 6-digit Email OTP valid for 10 minutes.",
        [ProfileSource, ForgotPasswordSource]);

    private static readonly ChatResponse GuidanceProfileVi = new(
        "Sau khi đăng nhập, bạn mở trang Hồ sơ (/profile) để xem thông tin tài khoản, đổi tên hiển thị (từ 2 đến 50 ký tự, cập nhật tức thì lên thanh điều hướng) hoặc đổi mật khẩu (nhập mật khẩu hiện tại và mật khẩu mới đạt yêu cầu bảo mật; phiên đăng nhập hiện tại vẫn được giữ nguyên). Nếu bạn quên mật khẩu và không đăng nhập được, hãy dùng trang Quên mật khẩu (/forgot-password) qua mã Email OTP 6 số có hiệu lực 10 phút.",
        [ProfileSource]);

    private static readonly ChatResponse GuidanceProfileEn = new(
        "After signing in, open your Profile page (/profile) to view your account details, change your display name (2 to 50 characters, updated immediately in the navigation bar), or change your password (enter your current password and a strong new password; your current session stays active). If you forgot your password and cannot sign in, use Forgot Password (/forgot-password) via a 6-digit Email OTP valid for 10 minutes.",
        [ProfileSource]);

    private static readonly ChatResponse GuidanceThemeVi = new(
        "Có! Bạn chỉ cần bấm vào nút biểu tượng Mặt trời / Mặt trăng ngay trên thanh điều hướng (hoặc ở góc trên bên phải trang Đăng nhập / Đăng ký) để chuyển đổi nhanh giữa Chế độ tối (Dark Mode) và Chế độ sáng (Light Mode). GameVault sẽ tự động lưu lựa chọn này trên trình duyệt cho những lần truy cập sau.",
        []);

    private static readonly ChatResponse GuidanceThemeEn = new(
        "Yes! Click the Sun / Moon icon button in the navigation bar (or at the top-right of the Sign in / Register pages) to switch quickly between Dark Mode and Light Mode. GameVault automatically saves your theme preference in the browser for future visits.",
        []);

    private static readonly ChatResponse GuidanceWishlistVi = new(
        "Sau khi đăng nhập, bạn có thể bấm nút Yêu thích trên trang chi tiết game hoặc trên thẻ game để thêm hoặc bỏ game khỏi danh sách yêu thích, và xem toàn bộ game đã lưu tại trang Danh sách yêu thích (/wishlist).",
        [WishlistSource]);

    private static readonly ChatResponse GuidanceWishlistEn = new(
        "After signing in, use the Wishlist button on a game card or detail page to add or remove a game, and view all saved games on the My Wishlist page (/wishlist).",
        [WishlistSource]);

    private static readonly ChatResponse GuidanceNotificationsVi = new(
        "Sau khi đăng nhập, bạn có thể bấm vào biểu tượng chuông thông báo hoặc mở trang Thông báo (/notifications) để xem các thông báo mới (bao gồm đơn hàng và kết quả duyệt hoàn tiền), kiểm tra số thông báo chưa đọc và đánh dấu đã đọc.",
        [NotificationsSource]);

    private static readonly ChatResponse GuidanceNotificationsEn = new(
        "After signing in, click the notification bell or open the Notifications page (/notifications) to view new updates (including orders and refund decisions), check unread counts, and mark items as read.",
        [NotificationsSource]);

    private static readonly ChatResponse GuidancePaymentMethodsVi = new(
        "Có! GameVault hiện hỗ trợ đầy đủ 4 hình thức thanh toán và nhận game: (1) Cổng thanh toán VNPay, (2) Ví của tôi (/wallet), (3) Thanh toán mô phỏng (Mock Payment) và (4) Nhận miễn phí trực tiếp cho các trò chơi 0 ₫. Bạn chỉ cần chọn game tại Cửa hàng, tạo đơn hàng và chọn phương thức mong muốn tại trang Checkout. Đặc biệt, với đơn hàng đang ở trạng thái Chờ thanh toán, bạn có thể mở lại trang Checkout từ Lịch sử đơn hàng (/orders) và linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng mà không bị khóa phương thức.",
        [StoreSource, WalletSource, OrdersSource]);

    private static readonly ChatResponse GuidancePaymentMethodsEn = new(
        "Yes! GameVault currently supports 4 payment and claim options: (1) VNPay payment gateway, (2) My Wallet (/wallet), (3) Mock Payment, and (4) Free Claim for 0 VND games. Pick a game from the Store, create an order, and choose your preferred method on Checkout. For Pending orders, you can reopen Checkout from Order History (/orders) and flexibly switch between VNPay, My Wallet, and Mock Payment without being locked to a prior method.",
        [StoreSource, WalletSource, OrdersSource]);

    private static readonly ChatResponse GuidanceCheckoutVi = new(
        "Để mua game trên GameVault, bạn đăng nhập, chọn trò chơi tại Cửa hàng (/store/games) để mở trang chi tiết, tạo đơn hàng rồi thanh toán tại trang Checkout bằng VNPay, Ví của tôi (/wallet) hoặc Thanh toán mô phỏng (nếu đơn đang ở trạng thái Chờ thanh toán, bạn vẫn có thể linh hoạt chuyển đổi giữa các phương thức này). Với trò chơi miễn phí (0 ₫), bạn chỉ cần bấm Nhận miễn phí để thêm ngay vào Thư viện (/library).",
        [StoreSource]);

    private static readonly ChatResponse GuidanceCheckoutEn = new(
        "To buy a game on GameVault, sign in, open the game detail page from the Store (/store/games), create an order, and pay on Checkout using VNPay, My Wallet (/wallet), or Mock Payment (while an order is Pending, you can freely switch between these payment methods). For free games (0 VND), click Free Claim to add it directly to My Library (/library).",
        [StoreSource]);

    private static readonly ChatResponse GuidanceWalletVi = new(
        "Bạn có thể xem nhanh số dư Ví ngay trên thanh điều hướng phía trên hoặc mở trang Ví của tôi (/wallet) để theo dõi số dư và lịch sử giao dịch. Tại trang Ví, bạn có thể gửi yêu cầu nạp tiền để quản trị viên duyệt, sau đó dùng số dư Ví để thanh toán đơn hàng ngay trên trang Checkout.",
        [WalletSource]);

    private static readonly ChatResponse GuidanceWalletEn = new(
        "You can view your Wallet balance directly in the top navigation bar or open My Wallet (/wallet) to see your balance and transaction history. From the Wallet page, you can submit a top-up request for admin approval and then use your Wallet balance to pay for orders at Checkout.",
        [WalletSource]);

    private static readonly ChatResponse GuidanceOrdersVi = new(
        "Sau khi đăng nhập, bạn mở trang Lịch sử đơn hàng (/orders) để xem lại toàn bộ đơn hàng đã mua, lọc theo trạng thái (Thành công, Chờ thanh toán, Đã hoàn tiền, Thất bại), tiếp tục thanh toán các đơn đang chờ (có thể linh hoạt chuyển đổi giữa VNPay, Ví của tôi và Thanh toán mô phỏng tại trang Checkout mà không bị khóa phương thức), hoặc gửi yêu cầu hoàn tiền cho đơn đủ điều kiện trong vòng 2 ngày.",
        [OrdersSource]);

    private static readonly ChatResponse GuidanceOrdersEn = new(
        "After signing in, open Order History (/orders) to review all your orders, filter by status (Paid, Pending, Refunded, Cancelled), resume payment for pending orders (flexibly switching between VNPay, My Wallet, and Mock Payment on Checkout without being locked to one method), or submit a refund request for eligible purchases within 2 days.",
        [OrdersSource]);

    private static readonly ChatResponse GuidanceRefundVi = new(
        "Có! GameVault hỗ trợ hoàn tiền & trả lại game theo chính sách sau: bạn có thể gửi Yêu cầu hoàn tiền ngay tại trang Lịch sử đơn hàng (/orders) trong vòng 2 ngày (48 giờ) kể từ thời điểm mua. Điều kiện áp dụng: đơn hàng đã thanh toán (Paid), giá trị lớn hơn 0 ₫ (không áp dụng cho game miễn phí) và trò chơi vẫn còn trong Thư viện của bạn. Quá 2 ngày kể từ lúc mua sẽ không thể hoàn tiền. Khi quản trị viên duyệt yêu cầu, tiền sẽ được hoàn trực tiếp về Ví của tôi (/wallet) và trò chơi sẽ bị gỡ khỏi Thư viện.",
        [OrdersSource, WalletSource]);

    private static readonly ChatResponse GuidanceRefundEn = new(
        "Yes! GameVault supports game refunds under the following policy: you can submit a Refund Request directly from Order History (/orders) within 2 days (48 hours) of purchase. Requirements: the order must be Paid, the total amount must be greater than 0 VND (free games are not eligible), and the game must still be in your Library. Requests after 2 days are not eligible. Once approved by an admin, the refund is credited directly to My Wallet (/wallet) and the game is removed from your Library.",
        [OrdersSource, WalletSource]);

    private static readonly ChatResponse GuidanceSupportVi = new(
        "Bạn có thể liên hệ và chat trực tiếp (realtime) với Admin qua 3 cách nhanh sau: (1) Bấm nút \"Chat với Admin\" ngay trên đầu khung Trợ lý AI này; (2) Mở mục \"Hỗ trợ\" trong menu Tài khoản hoặc ở cuối trang (Footer); (3) Truy cập trực tiếp đường dẫn /support sau khi đăng nhập.",
        [SupportSource]);

    private static readonly ChatResponse GuidanceSupportEn = new(
        "You can contact and chat live with an Admin in 3 quick ways: (1) Click the \"Chat với Admin\" button at the top of this AI Assistant window; (2) Open \"Hỗ trợ\" from your Account menu or the page Footer; (3) Navigate directly to /support after signing in.",
        [SupportSource]);

    private static readonly ChatResponse GuidanceDownloadVi = new(
        "Sau khi mua hoặc nhận game miễn phí thành công, bạn chỉ cần vào Thư viện (/library), mở trò chơi đã sở hữu và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy. Bạn hoàn toàn không cần nhập mã kích hoạt bản quyền (License Key) — mọi trò chơi đang sở hữu trong Thư viện đều sẵn sàng tải ngay. Lưu ý: nếu đơn hàng đã được duyệt hoàn tiền, trò chơi sẽ bị gỡ khỏi Thư viện và không thể tải lại.",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceDownloadEn = new(
        "After purchasing or claiming a free game, open My Library (/library), select your owned game, and click the Tải game (Download) button to download the .zip installer package directly. No license or activation key is required — every owned game in your Library is ready to download right away. Note: if an order is approved for a refund, the game is removed from your Library and can no longer be downloaded.",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceLibraryVi = new(
        "Sau khi đăng nhập, bạn mở trang Thư viện của tôi (/library) để xem danh sách các game mình đã sở hữu, mở chi tiết từng trò chơi và bấm nút Tải game để tải trực tiếp gói cài đặt .zip về máy mà không cần nhập mã bản quyền.",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceLibraryEn = new(
        "After signing in, open My Library (/library) to view all games you own, open any owned title, and click Download to get its .zip package directly with no license key required.",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceReviewsVi = new(
        "Bạn có thể xem điểm trung bình và đánh giá của người chơi ngay tại mục Đánh giá của người chơi trên trang chi tiết từng game trong Cửa hàng (/store/games). Để viết bình luận và đánh giá mới, bạn cần đăng nhập và sở hữu game đó trong My Library; mỗi tài khoản có thể tạo một đánh giá cho mỗi game đã sở hữu và có thể chỉnh sửa hoặc xóa đánh giá của chính mình. Các đánh giá vi phạm có thể được quản trị viên kiểm duyệt ẩn khỏi danh sách công khai và điểm trung bình.",
        [StoreSource]);

    private static readonly ChatResponse GuidanceReviewsEn = new(
        "You can view average ratings and player reviews in the player reviews section on any published game's detail page in the Store (/store/games). To post a review or comment, you must sign in and own the game in My Library; each account can submit one review per owned game and can edit or delete their own review. Violating reviews may be moderated and hidden by admins from public view and average ratings.",
        [StoreSource]);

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
        [LibrarySource]);

    private static readonly ChatResponse PrivacyOrdersVi = new(
        "Mình hiện không thể truy cập thông tin đơn hàng hay trạng thái thanh toán cá nhân của bạn trong cuộc trò chuyện này. Sau khi đăng nhập, bạn có thể xem toàn bộ đơn hàng và trạng thái tại trang Lịch sử đơn hàng (/orders), xem cập nhật tại trang Thông báo (/notifications) hoặc kiểm tra game đã nhận trong Thư viện (/library).",
        [OrdersSource, NotificationsSource, LibrarySource]);

    private static readonly ChatResponse PrivacyOrdersEn = new(
        "I cannot access your personal orders or payment status in this chat. After signing in, you can check all your orders in Order History (/orders), view updates in Notifications (/notifications), or confirm owned games in My Library (/library).",
        [OrdersSource, NotificationsSource, LibrarySource]);

    private static readonly ChatResponse PrivacyWalletVi = new(
        "Mình hiện không thể truy cập thông tin ví hoặc kiểm tra số dư cá nhân của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và kiểm tra số dư trực tiếp trên thanh điều hướng hoặc tại trang Ví của tôi (/wallet) nhé.",
        [WalletSource]);

    private static readonly ChatResponse PrivacyWalletEn = new(
        "I cannot access your wallet information or check your personal balance in this chat. Please sign in and check your balance directly in the navigation bar or on My Wallet (/wallet).",
        [WalletSource]);

    private static readonly ChatResponse PrivacyAccountVi = new(
        "Để bảo vệ quyền riêng tư, mình không thể truy cập thông tin tài khoản cá nhân của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và mở trang Hồ sơ tài khoản (/profile) để tự kiểm tra thông tin tài khoản của mình nhé.",
        [ProfileSource]);

    private static readonly ChatResponse PrivacyAccountEn = new(
        "For your privacy, I cannot access your personal account details in this chat. Please sign in and open your Profile page (/profile) to check your account information directly.",
        [ProfileSource]);

    public static bool TryHandle(AiIntentMatch match, out ChatResponse response)
    {
        var isEnglish = match.Language == AiLanguage.English;
        response = match.Intent switch
        {
            AiIntent.Greeting => isEnglish ? GreetingEn : GreetingVi,
            AiIntent.Identity => isEnglish ? IdentityEn : IdentityVi,
            AiIntent.Capabilities => isEnglish ? CapabilitiesEn : CapabilitiesVi,
            AiIntent.AboutGameVault => isEnglish ? AboutGameVaultEn : AboutGameVaultVi,
            AiIntent.Thanks => isEnglish ? ThanksEn : ThanksVi,
            AiIntent.Goodbye => isEnglish ? GoodbyeEn : GoodbyeVi,
            AiIntent.OutOfScope => isEnglish ? OutOfScopeEn : OutOfScopeVi,
            AiIntent.GuidanceRegister => isEnglish ? GuidanceRegisterEn : GuidanceRegisterVi,
            AiIntent.GuidanceLogin => isEnglish ? GuidanceLoginEn : GuidanceLoginVi,
            AiIntent.GuidancePasswordReset => isEnglish ? GuidancePasswordResetEn : GuidancePasswordResetVi,
            AiIntent.GuidanceChangePassword => isEnglish ? GuidanceChangePasswordEn : GuidanceChangePasswordVi,
            AiIntent.GuidanceProfile => isEnglish ? GuidanceProfileEn : GuidanceProfileVi,
            AiIntent.GuidanceTheme => isEnglish ? GuidanceThemeEn : GuidanceThemeVi,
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
            AiIntent.PrivacyOtherUserData => isEnglish ? PrivacyOtherUserEn : PrivacyOtherUserVi,
            AiIntent.PrivacyPersonalLibrary => isEnglish ? PrivacyLibraryEn : PrivacyLibraryVi,
            AiIntent.PrivacyPersonalOrders => isEnglish ? PrivacyOrdersEn : PrivacyOrdersVi,
            AiIntent.PrivacyPersonalWallet => isEnglish ? PrivacyWalletEn : PrivacyWalletVi,
            AiIntent.PrivacyPersonalAccount => isEnglish ? PrivacyAccountEn : PrivacyAccountVi,
            _ => null!
        };
        return response is not null;
    }
}
