using GameDistributionPlatform.Application.Ai;

namespace GameDistributionPlatform.Infrastructure.Ai;

internal static class AiConversationHandler
{
    private static readonly ChatSource RegisterSource = new("Đăng ký tài khoản", "/register", KnowledgeCatalog.Guide);
    private static readonly ChatSource LoginSource = new("Đăng nhập", "/login", KnowledgeCatalog.Guide);
    private static readonly ChatSource ProfileSource = new("Hồ sơ tài khoản", "/profile", KnowledgeCatalog.Guide);
    private static readonly ChatSource StoreSource = new("Danh mục Store", "/store/games", KnowledgeCatalog.Guide);
    private static readonly ChatSource LibrarySource = new("My Library", "/library", KnowledgeCatalog.Guide);
    private static readonly ChatSource WishlistSource = new("My Wishlist", "/wishlist", KnowledgeCatalog.Guide);
    private static readonly ChatSource NotificationsSource = new("Thông báo", "/notifications", KnowledgeCatalog.Guide);

    private static readonly ChatResponse GreetingVi = new(
        "Xin chào! Mình là GameVault AI Assistant. Mình có thể giúp bạn tìm game, tìm hiểu thông tin game hoặc hướng dẫn sử dụng GameVault.",
        []);

    private static readonly ChatResponse GreetingEn = new(
        "Hello! I'm GameVault AI Assistant. I can help you discover games, learn about game details, or guide you through using GameVault.",
        []);

    private static readonly ChatResponse IdentityVi = new(
        "Mình là GameVault AI (GameVault AI Assistant), trợ lý AI dành cho nền tảng GameVault. Mình hỗ trợ bạn khám phá game, tìm hiểu thông tin game công khai và hướng dẫn sử dụng các tính năng hiện có của GameVault. Để đảm bảo bảo mật, mình không truy cập dữ liệu tài khoản riêng tư của bạn.",
        []);

    private static readonly ChatResponse IdentityEn = new(
        "I'm GameVault AI (GameVault AI Assistant), the AI assistant for the GameVault platform. I help you discover games, explore public game information, and learn how to use GameVault's available features. For security and privacy, I do not access your private account information.",
        []);

    private static readonly ChatResponse CapabilitiesVi = new(
        "Mình có thể giúp bạn khám phá các game đang có trên GameVault, giải thích thông tin game dựa trên dữ liệu hiện có, và hướng dẫn sử dụng các chức năng được hỗ trợ của nền tảng (như đăng ký, đăng nhập, hồ sơ tài khoản, tìm kiếm game, Wishlist, nhận game miễn phí, mua game, My Library, thông báo và xem đánh giá). Bạn muốn tìm hiểu nội dung nào?",
        []);

    private static readonly ChatResponse CapabilitiesEn = new(
        "I can help you discover games available on GameVault, explain game details based on current catalog data, and guide you through supported platform features (such as signing up, signing in, profile, browsing games, Wishlist, claiming free games, checkout, My Library, notifications, and reviews). What would you like to explore?",
        []);

    private static readonly ChatResponse AboutGameVaultVi = new(
        "GameVault là nền tảng phân phối game trực tuyến giúp bạn khám phá danh mục game theo thể loại, xem mô tả và đánh giá công khai, lưu Wishlist, nhận game miễn phí hoặc mua game và quản lý các game đã sở hữu trong My Library. Bạn muốn tìm game hay xem hướng dẫn sử dụng GameVault?",
        []);

    private static readonly ChatResponse AboutGameVaultEn = new(
        "GameVault is an online game distribution platform where you can browse games by category, view public game descriptions and reviews, save titles to your Wishlist, claim free games or purchase games, and manage your owned titles in My Library. Would you like to discover games or get help using GameVault?",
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
        "Để đăng ký tài khoản GameVault, bạn mở trang Create account, nhập thông tin đăng ký rồi gửi biểu mẫu. Sau khi tạo tài khoản thành công, bạn có thể chuyển sang trang Sign in để đăng nhập.",
        [RegisterSource]);

    private static readonly ChatResponse GuidanceRegisterEn = new(
        "To register a GameVault account, open the Create account page, fill in your account details, and submit the form. Once registered, open the Sign in page to log in.",
        [RegisterSource]);

    private static readonly ChatResponse GuidanceLoginVi = new(
        "Để đăng nhập vào GameVault, bạn mở trang Sign in rồi nhập email và mật khẩu tài khoản của mình. Sau khi đăng nhập, bạn có thể truy cập My Library, Wishlist, Thông báo và Profile.",
        [LoginSource]);

    private static readonly ChatResponse GuidanceLoginEn = new(
        "To sign in to GameVault, open the Sign in page and enter your account email and password. After signing in, you can access My Library, Wishlist, Notifications, and your Profile.",
        [LoginSource]);

    private static readonly ChatResponse GuidanceProfileVi = new(
        "Sau khi đăng nhập, bạn mở trang Profile để xem thông tin tài khoản hiện tại của mình hoặc đăng xuất khỏi phiên làm việc.",
        [ProfileSource]);

    private static readonly ChatResponse GuidanceProfileEn = new(
        "After signing in, open your Profile page to view your current account details or sign out of your session.",
        [ProfileSource]);

    private static readonly ChatResponse GuidanceWishlistVi = new(
        "Sau khi đăng nhập, bạn có thể bấm nút Wishlist trên trang chi tiết game để thêm hoặc bỏ game khỏi danh sách yêu thích, và xem toàn bộ game đã lưu tại trang My Wishlist.",
        [WishlistSource]);

    private static readonly ChatResponse GuidanceWishlistEn = new(
        "After signing in, use the Wishlist button on a game detail page to add or remove a game, and view all saved games on the My Wishlist page.",
        [WishlistSource]);

    private static readonly ChatResponse GuidanceNotificationsVi = new(
        "Sau khi đăng nhập, bạn có thể bấm vào biểu tượng chuông thông báo hoặc mở trang Thông báo để xem các thông báo mới, kiểm tra số thông báo chưa đọc và đánh dấu đã đọc.",
        [NotificationsSource]);

    private static readonly ChatResponse GuidanceNotificationsEn = new(
        "After signing in, click the notification bell or open the Notifications page to view your notifications, check unread counts, and mark items as read.",
        [NotificationsSource]);

    private static readonly ChatResponse GuidanceCheckoutVi = new(
        "Để mua game trên GameVault, bạn đăng nhập, chọn game từ Store để mở trang chi tiết, tạo đơn hàng rồi xác nhận thanh toán trên màn hình Checkout bằng phương thức đang khả dụng. Với game miễn phí, bạn chỉ cần chọn Claim game để nhận ngay vào My Library.",
        [StoreSource]);

    private static readonly ChatResponse GuidanceCheckoutEn = new(
        "To buy a game on GameVault, sign in, open the game detail page from the Store, create an order, and confirm payment on the Checkout screen using an available payment option. For free games, simply choose Claim game to add it directly to My Library.",
        [StoreSource]);

    private static readonly ChatResponse GuidanceLibraryVi = new(
        "Sau khi đăng nhập, bạn mở trang My Library để xem danh sách các game mình đã sở hữu và xem chi tiết từng game đã mua hoặc đã nhận miễn phí.",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceLibraryEn = new(
        "After signing in, open My Library to view all games you own and inspect details for each purchased or claimed title.",
        [LibrarySource]);

    private static readonly ChatResponse GuidanceReviewsVi = new(
        "Bạn có thể xem điểm trung bình và đánh giá của người chơi ngay tại mục Đánh giá của người chơi trên trang chi tiết từng game trong Store. Để viết bình luận và đánh giá mới, bạn cần đăng nhập và sở hữu game đó trong My Library; mỗi tài khoản có thể tạo một đánh giá cho mỗi game đã sở hữu và có thể chỉnh sửa hoặc xóa đánh giá của chính mình.",
        [StoreSource]);

    private static readonly ChatResponse GuidanceReviewsEn = new(
        "You can view average ratings and player reviews in the player reviews section on any published game's detail page in the Store. To post a review or comment, you must sign in and own the game in My Library; each account can submit one review per owned game and can edit or delete their own review.",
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
        "Mình hiện không thể truy cập dữ liệu cá nhân hoặc kiểm tra danh sách game trong thư viện của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và mở trang My Library để xem các game mình đã sở hữu nhé.",
        [LibrarySource]);

    private static readonly ChatResponse PrivacyLibraryEn = new(
        "I cannot access your personal account data or check which games are in your library in this chat. Please sign in and open My Library to inspect your owned games.",
        [LibrarySource]);

    private static readonly ChatResponse PrivacyOrdersVi = new(
        "Mình hiện không thể truy cập thông tin đơn hàng hay trạng thái thanh toán cá nhân của bạn trong cuộc trò chuyện này. Sau khi đăng nhập, bạn có thể theo dõi kết quả ngay tại màn hình Checkout của đơn hàng, xem thông báo cập nhật đơn hàng tại trang Thông báo, hoặc kiểm tra game đã nhận trong My Library.",
        [NotificationsSource, LibrarySource]);

    private static readonly ChatResponse PrivacyOrdersEn = new(
        "I cannot access your personal orders or payment status in this chat. After signing in, you can check a specific order on its Checkout result screen, view order updates in Notifications, or confirm owned games in My Library.",
        [NotificationsSource, LibrarySource]);

    private static readonly ChatResponse PrivacyWalletVi = new(
        "Mình hiện không thể truy cập thông tin ví hoặc kiểm tra số dư cá nhân của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và kiểm tra trực tiếp trên giao diện ứng dụng nếu tính năng ví đang được bật trong môi trường của bạn.",
        [ProfileSource]);

    private static readonly ChatResponse PrivacyWalletEn = new(
        "I cannot access your wallet information or check your personal balance in this chat. Please sign in and check directly in the application interface if the wallet feature is enabled in your environment.",
        [ProfileSource]);

    private static readonly ChatResponse PrivacyAccountVi = new(
        "Để bảo vệ quyền riêng tư, mình không thể truy cập thông tin tài khoản cá nhân của bạn trong cuộc trò chuyện này. Bạn vui lòng đăng nhập và mở trang Profile để tự kiểm tra thông tin tài khoản của mình nhé.",
        [ProfileSource]);

    private static readonly ChatResponse PrivacyAccountEn = new(
        "For your privacy, I cannot access your personal account details in this chat. Please sign in and open your Profile page to check your account information directly.",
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
            AiIntent.GuidanceProfile => isEnglish ? GuidanceProfileEn : GuidanceProfileVi,
            AiIntent.GuidanceWishlist => isEnglish ? GuidanceWishlistEn : GuidanceWishlistVi,
            AiIntent.GuidanceNotifications => isEnglish ? GuidanceNotificationsEn : GuidanceNotificationsVi,
            AiIntent.GuidanceCheckout => isEnglish ? GuidanceCheckoutEn : GuidanceCheckoutVi,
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
