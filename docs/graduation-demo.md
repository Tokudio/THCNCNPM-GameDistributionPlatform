# Kịch bản bảo vệ đồ án GameDistributionPlatform

Thời lượng dự kiến **12 phút**. Kịch bản chính dùng Local Published Demo và các giao dịch đã lưu. Người trình bày đi qua Store, tài khoản Buyer và tài khoản Admin. Giữ một cửa sổ riêng tư và kết thúc phiên Buyer trước khi mở phiên Admin.

## Chuẩn bị trước giờ trình bày

- Chạy Local Demo với artifact đã xác minh. Mở `https://localhost:7467/health/live` và `/health/ready`, cả hai cần trả `200`. Nếu dùng cổng khác, cập nhật origin của các đường dẫn bên dưới. [Khởi động lại và xử lý sự cố](final-checklist.md#khởi-động-lại-demo).
- Chuẩn bị sẵn cửa sổ SQL read-only hoặc phần ERD nếu cần trình bày quan hệ dữ liệu. Lấy OrderId của Signal Path và Orbit Courier từ hai đơn sẵn có trong **Đơn hàng**. Mở từng hàng, lấy GUID cuối route `/admin/orders/:id`, rồi chuẩn bị hai địa chỉ `/checkout/<OrderId>/result` để mở bằng tài khoản Buyer. Không ghi dữ liệu khi chuẩn bị.
- Dùng tài khoản Demo có sẵn. Nhập mật khẩu ngoài phần ghi hình hoặc đăng nhập trước, giữ JWT và màn hình DevTools chứa Authorization ngoài nội dung trình chiếu. Nếu cần giải thích request, dùng sơ đồ có tên header `Authorization: Bearer <access-token>`. [Authentication](security.md#authentication).

## 1. Giới thiệu · 1 phút 30 giây

| | |
|---|---|
| Mục tiêu | Nêu bài toán phân phối game và phạm vi MVP. |
| Thao tác | Mở `/store`. Chỉ ra lối vào Store, đăng nhập và khu vực quản trị sẽ trình bày sau. |
| Lời trình bày | “GameDistributionPlatform giúp người chơi tìm game, mua hoặc claim trong môi trường Demo, quản lý quyền sở hữu và tải game. Quản trị viên quản lý catalog và theo dõi người dùng, đơn hàng. Angular 21 gọi ASP.NET Core Web API .NET 10 trên cùng origin. EF Core và SQL Server lưu dữ liệu, Identity và JWT bảo vệ các thao tác theo vai trò.” |
| Kỳ vọng | Trang Store hiển thị trên HTTPS localhost. |
| Dự phòng | Dùng tài liệu kiến trúc và ERD để giới thiệu giới hạn triển khai. |

[Kiến trúc phần mềm](architecture.md) · [ERD](database.md).

## 2. Public Store · 1 phút 30 giây

| | |
|---|---|
| Mục tiêu | Cho thấy Guest tìm game theo tên và category, rồi mở Game Detail. |
| Thao tác | Từ **Store**, bấm **Explore all games**. Nhập **Mosaic Ruins** vào **Search games by title**, dùng nút có nhãn **Search catalog**. Quay về Store, chọn **Strategy** trong **Explore by genre** rồi mở **Signal Path**. Nhắc **Orbit Courier** là game miễn phí. |
| Lời trình bày | “Backend phân trang và chỉ đưa game Published vào Store. Strategy giới hạn kết quả theo category. Game Detail đọc dữ liệu theo GameId.” |
| Kỳ vọng | Search trả Mosaic Ruins, Strategy trả Signal Path. Signal Path hiển thị giá gốc 80.000 VND và giá sau giảm là 60.000 VND. |
| Dự phòng | Mở trực tiếp `/store/games` và Game Detail bằng GUID từ bảng dữ liệu Demo. Nếu Catalog API lỗi, giải thích các truy vấn từ API Reference. |

[Hướng dẫn Store](user-guide.md#guest--xem-store) · [GameId Demo](phase-11.4.md#database-và-dữ-liệu-mẫu).

## 3. Authentication · 1 phút

| | |
|---|---|
| Mục tiêu | Minh họa đăng nhập và ranh giới xác thực. |
| Thao tác | Mở `/profile` trong phiên Guest để thấy **Sign in**. Đăng nhập Buyer rồi xem **My profile**. |
| Lời trình bày | “Identity kiểm tra mật khẩu. Backend phát JWT có thời hạn. Khi request được bảo vệ đến, server xác minh JWT và đọc lại trạng thái tài khoản và roles. Buyer có role User. Angular dùng thông tin đó để điều hướng.” |
| Kỳ vọng | Buyer quay lại Profile. Admin UI/API bị từ chối đối với role User. |
| Dự phòng | Dùng phiên Buyer đã chuẩn bị riêng. Nếu đăng nhập bị giới hạn, đợi theo `Retry-After` rồi tiếp tục. Trình bày sơ đồ đăng nhập trong lúc chờ. |

[Authentication flow](security.md#authentication) · [Role và Ownership](security.md#authorization-và-ownership).

## 4. Checkout & Payment · 2 phút

| | |
|---|---|
| Mục tiêu | Giải thích giá server-side, snapshot, Order, Mock Payment và kết quả. |
| Thao tác | Mở Game Detail của Signal Path và xem **View in My Library**. Trong cùng phiên Buyer, mở `/checkout/<OrderId Signal Path>/result` đã chuẩn bị. |
| Lời trình bày | “Với game chưa sở hữu, **Buy game** gửi GameId, server lấy giá và Discount từ DB. Signal Path giảm 25%, từ 80.000 còn 60.000 VND. Giá thanh toán được giữ trong Order và OrderItem. Mock Payment thành công ghi Payment, đánh dấu Paid và cấp Ownership trong một transaction. Số tiền trên màn hình là dữ liệu mô phỏng.” |
| Kỳ vọng | **Payment successful**, game Signal Path và Order Code của đơn đã lưu. |
| Dự phòng | Đối chiếu đơn cũ ở **Đơn hàng** của Admin và dùng sơ đồ Checkout để minh họa bước **Review your order**, **Continue to payment** và **Confirm payment**. |

[Checkout và giao dịch](checkout-payment.md) · [Published Checkout E2E Phase 11.4.2](phase-11.4.md#published-chrome-e2e).

## 5. My Library · 1 phút

| | |
|---|---|
| Mục tiêu | Nối kết quả Checkout với quyền sở hữu. |
| Thao tác | Bấm **Go to My Library**. Mở Signal Path. Từ Store Detail, thử **View in My Library** và refresh chi tiết. Nếu còn thời gian, mở `/checkout/<OrderId Orbit Courier>/result` để xem **Game claimed**. |
| Lời trình bày | “Library dùng GameId cùng UserId từ JWT. Free Claim tạo Order Paid 0 VND và cấp Ownership. Tab Library của Buyer có cả Signal Path và Orbit Courier.” |
| Kỳ vọng | Đúng hai game đã sở hữu và chi tiết Signal Path giữ nguyên sau refresh. |
| Dự phòng | Mở `/library`, hoặc tải lại đúng origin trong cửa sổ đang đăng nhập Buyer. Nếu UI lỗi, dùng sơ đồ ERD để lần từ OrderItem tới UserLibrary. |

[My Library](library-download.md) · [ERD nghiệp vụ](database.md#erd-nghiệp-vụ).

## 6. Secure Download · 1 phút 30 giây

| | |
|---|---|
| Mục tiêu | Minh họa quyền truy cập đối với file private. |
| Thao tác | Tại Library Detail của Signal Path, chờ nút **Tải game** xuất hiện, nhấn và kiểm tra Chrome đã tải `demo-signal-path.zip`. |
| Lời trình bày | “Download Info kiểm tra gói ZIP sẵn sàng. Request tải lại xác thực Bearer token và kiểm tra Ownership. File nằm ngoài `wwwroot`. Guest nhận 401. User khác đã đăng nhập nhận 404 khi truy cập game ngoài Library.” |
| Kỳ vọng | Một ZIP mẫu được tải, còn URL static của gói trả 404. |
| Dự phòng | Kiểm tra mapping GameId và artifact, hoặc dùng bảng response và SHA-256 đã xác minh để giải thích. |

[Download Info và File Response](library-download.md#download-info-và-file-response) · [Published Verification](phase-11.7.md).

## 7. Admin · 2 phút

| | |
|---|---|
| Mục tiêu | Minh họa role Admin và chức năng quản trị ở chế độ xem. |
| Thao tác | Tại Profile của Buyer, bấm **Log out**. Vào `/admin` và đăng nhập Admin. Qua **Tổng quan**, **Quản lý game**, **Danh mục**, **Đơn hàng**, **Người dùng**. Mở chi tiết Order Signal Path và một user Demo. |
| Lời trình bày | “Dashboard tổng hợp catalog, tài khoản và đơn hàng. Admin có thể quản lý vòng đời game và category, tra cứu Order/Payment và quản lý trạng thái user. Backend kiểm tra role Admin trên các endpoint và có quy tắc bảo vệ Admin active cuối cùng.” |
| Kỳ vọng | Các màn hình có dữ liệu. Đơn Signal Path hiển thị giao dịch mô phỏng của Buyer. |
| Dự phòng | Mở trực tiếp `/admin`, `/admin/games`, `/admin/categories`, `/admin/orders`, `/admin/users` bằng phiên Admin đã chuẩn bị. Nếu Admin unavailable, dùng User Guide và API Reference. |

[Admin User Guide](user-guide.md#admin--quản-trị-catalog-và-xem-báo-cáo) · [Admin API](api.md#admin-dashboard).

## 8. Kết luận · 1 phút 30 giây

| | |
|---|---|
| Mục tiêu | Chốt kết quả đồ án và phần việc trước Public Production. |
| Thao tác | Mở Architecture, ERD và bảng kết quả regression. Chỉ ra giao điểm giữa transaction, unique index và Ownership. |
| Lời trình bày | “Local Demo đã chạy Store, Identity, Checkout mô phỏng, Library, tải ZIP và Admin. Các quy tắc nghiệp vụ được kiểm chứng bằng tests SQLite và SQL Server Live, còn bản publish được thử qua Chrome. Bước Public Production cần real payment, private storage, ingress và CSP, quản lý secrets, monitoring, backup vận hành và quy trình cấp Admin.” |
| Kỳ vọng | Hội đồng phân biệt được phạm vi MVP, các kết quả kiểm thử và các hạng mục cần phê duyệt tiếp. |
| Dự phòng | Trình bày từ tài liệu offline và nói rõ phần nào đã kiểm tra ở lần chuẩn bị, phần nào là historical evidence. |

[Báo cáo](phase-11.7.md) · [Checklist](final-checklist.md) · [Câu hỏi bảo vệ](defense-questions.md).

## Tùy chọn trình diễn một giao dịch mới

Chủ dự án có thể chọn trình diễn live sau khi duyệt thao tác ghi trong chính catalog Demo. Xác nhận tài khoản và game còn đủ điều kiện, chấp nhận dữ liệu Demo thay đổi, rồi dùng **Buy game** hoặc **Claim game** theo [User Guide](user-guide.md#mua-game-mô-phỏng). Buyer hiện đã sở hữu Signal Path và Orbit Courier, vì vậy dùng kết quả sẵn có trong kịch bản chính. Nếu có Pending Order, kiểm tra và tiếp tục đơn hiện có. Chọn thời điểm tạo backup checkpoint riêng nếu cần giữ nguyên trạng thái trước buổi bảo vệ. Phần Admin trong kịch bản chỉ xem dữ liệu.
