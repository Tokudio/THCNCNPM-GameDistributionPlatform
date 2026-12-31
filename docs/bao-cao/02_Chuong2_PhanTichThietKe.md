# CHƯƠNG 2: ĐẶC TẢ YÊU CẦU VÀ PHÂN TÍCH - THIẾT KẾ HỆ THỐNG

## 2.1. Yêu cầu người dùng

### 2.1.1. Xác định tác nhân hệ thống

Hệ thống GameVault phục vụ ba nhóm tác nhân chính có phân cấp quyền hạn rõ ràng được thực thi chặt chẽ ở cả tầng giao diện (Angular Route Guards) và tầng máy chủ (ASP.NET Core JWT Authentication & Role-Based Authorization, nạp lại vai trò và trạng thái `IsActive` trực tiếp từ SQL Server trên mỗi yêu cầu xác thực).

**Bảng 2.1: Danh sách các tác nhân (Actors) của hệ thống GameVault**

| STT | Tác nhân | Vai trò (Role) | Mô tả phạm vi tương tác |
|---|---|---|---|
| 1 | **Khách vãng lai (Guest)** | Chưa đăng nhập | Khám phá Trang chủ và Danh mục trò chơi công khai (`Published`), tìm kiếm/lọc theo thể loại và giá sau giảm, xem chi tiết trò chơi/cấu hình/đánh giá công khai, đổi chế độ Sáng/Tối, đăng ký tài khoản, đăng nhập, khôi phục mật khẩu bằng Email OTP và trò chuyện song ngữ Anh–Việt với Trợ lý AI GameVault. |
| 2 | **Người dùng / Game thủ (User)** | `User` | Kế thừa toàn bộ quyền của Khách vãng lai; quản lý Hồ sơ cá nhân (đổi tên hiển thị, đổi mật khẩu), lưu Danh sách yêu thích (Wishlist), tạo đơn và thanh toán (VNPay / Ví / Nhận miễn phí 0 ₫), quản lý Ví với hai kênh nạp tiền (**Nạp tự động VNPay `WTP-`** và **Yêu cầu nạp thủ công**), xem Lịch sử đơn hàng, gửi yêu cầu hoàn tiền trong 48 giờ, mở Thư viện tải trực tiếp gói `.zip`, viết/sửa/xóa đánh giá game đã sở hữu, nhận Thông báo và chat trực tiếp realtime với Admin. |
| 3 | **Quản trị viên (Admin)** | `Admin` | Kế thừa các thao tác nền tảng và toàn quyền truy cập cổng quản trị `/admin`: xem Dashboard KPI 7/30 ngày, thống kê 4 trạng thái đơn hàng & Top 5 bán chạy (loại trừ đơn hoàn tiền), nhận thông báo thời gian thực khi có yêu cầu nạp tiền/chat hỗ trợ mới, CRUD Trò chơi/Thể loại & upload/xóa gói `.zip` (tự động đồng bộ Vector Store AI), quản lý Đơn hàng, duyệt/từ chối Hoàn tiền 48h, duyệt/từ chối Yêu cầu nạp tiền Ví thủ công, quản lý tài khoản Người dùng (khóa/mở, phân quyền), kiểm duyệt ẩn/khôi phục Đánh giá, phản hồi Chat hỗ trợ realtime và kích hoạt Reindex tri thức AI. |

### 2.1.2. Mô tả yêu cầu người dùng

Các yêu cầu nghiệp vụ thực tế của sản phẩm được tổ chức thành hai khối chính:

**A. Khối 14 nhóm chức năng nền tảng phân phối trò chơi GameVault:**
1. **Xác thực & Phiên làm việc:** Đăng ký tài khoản mới (mật khẩu tối thiểu 8 ký tự gồm chữ hoa, chữ thường, chữ số, ký tự đặc biệt), đăng nhập với tùy chọn *Ghi nhớ đăng nhập* (JWT 14 ngày thay vì 60 phút), đăng xuất và chặn đăng nhập nếu tài khoản bị tạm khóa.
2. **Khôi phục mật khẩu qua Email OTP:** Gửi mã OTP 6 số (lưu dạng băm HMAC-SHA256 `OtpHash`, hiệu lực 10 phút, tối đa 5 lần thử sai) qua SMTP hoặc cơ chế Console Fallback ở môi trường cục bộ để đặt lại mật khẩu an toàn.
3. **Quản lý Hồ sơ cá nhân (`/profile`):** Xem thông tin tài khoản, đổi tên hiển thị (2–50 ký tự, cập nhật tức thì lên thanh điều hướng) và đổi mật khẩu khi đã đăng nhập mà vẫn giữ nguyên phiên hợp lệ.
4. **Cửa hàng & Bộ lọc thông minh (`/store`, `/store/games`, `/store/games/:id`):** Hiển thị trò chơi nổi bật, trò chơi mới đáng chú ý, tìm theo tên, lọc theo thể loại hoạt động, sắp xếp và lọc khoảng giá dựa trên **giá thực tế sau giảm**, xem mô tả, ảnh/video gallery và cấu hình máy tối thiểu/đề nghị.
5. **Danh sách yêu thích (`/wishlist`):** Thêm/bỏ yêu thích nhanh trên thẻ game và trang chi tiết, xem toàn bộ danh sách đã lưu để quay lại mua thuận tiện.
6. **Đặt hàng & Thanh toán đa phương thức (`/checkout/:id`):** Hỗ trợ nhận miễn phí 0 ₫ (Free Claim), VNPay Sandbox (`HMAC-SHA512`), Ví của tôi và Thanh toán mô phỏng (chỉ bật ở cục bộ; ở Production mặc định chọn tab **VNPay**); cho phép chuyển đổi phương thức linh hoạt trên đơn đang `Pending` và chặn thanh toán trùng trên đơn đã `Paid`/`Refunded`.
7. **Ví điện tử & Sổ cái bất biến (`/wallet`, `/wallet/vnpay-return`):** Hiển thị số dư Ví VND ngay trên thanh điều hướng; hỗ trợ song song **Nạp tự động qua VNPay (`WTP-`)** cộng tiền tức thì không cần chờ duyệt (bảo vệ bằng `HMAC-SHA512`, `Serializable` và chống cộng trùng qua Return URL + IPN) và **Yêu cầu nạp tiền thủ công** chờ Quản trị viên duyệt; ghi nhận đầy đủ sổ cái giao dịch bất biến (`WalletTransactions`).
8. **Lịch sử đơn hàng (`/orders`):** Tra cứu toàn bộ đơn hàng của chính mình (chống IDOR), lọc theo trạng thái (`Pending`, `Paid`, `Cancelled`, `Refunded`), tiếp tục thanh toán đơn chờ.
9. **Hoàn tiền & Trả lại game trong 48 giờ (`/orders`, `/admin/refunds`):** Gửi yêu cầu hoàn tiền kèm lý do (10–500 ký tự) cho đơn trả phí còn trong 48 giờ và còn sở hữu; khi Admin duyệt sẽ hoàn tiền về Ví và thu hồi game khỏi Thư viện trong một giao dịch nguyên tử.
10. **Thư viện & Tải trực tiếp gói `.zip` (`/library`, `/library/:gameId`):** Quản lý game đã sở hữu và tải trực tiếp gói cài đặt `.zip` không cần nhập License Key theo cơ chế dự phòng 3 tầng bảo mật.
11. **Đánh giá trò chơi & Kiểm duyệt:** Người sở hữu game viết/sửa/xóa đánh giá 1–5 sao (tối đa 1 đánh giá/game, bình luận ≤ 1.000 ký tự); Admin có quyền ẩn/khôi phục đánh giá vi phạm (đánh giá ẩn tự động loại khỏi điểm trung bình).
12. **Hệ thống Thông báo (`/notifications`):** Thông báo tự động cho Người dùng khi mua/nhận game, nạp ví VNPay thành công hoặc có kết quả duyệt hoàn tiền, đồng thời gửi **thông báo thời gian thực cho Admin** khi phát sinh yêu cầu nạp tiền thủ công hoặc hội thoại hỗ trợ mới.
13. **Hỗ trợ trực tiếp realtime (`/support`, `/admin/support`):** Kênh chat hai chiều theo thời gian thực qua SignalR WebSocket giữa Người dùng và Quản trị viên, quản lý trạng thái hội thoại (`Open` / `Resolved`) và số tin chưa đọc.
14. **Giao diện Sáng/Tối & Cổng Quản trị (`/admin`):** Chuyển đổi mượt Dark/Light Mode không nháy màn hình, đồng bộ múi giờ Việt Nam (`UTC+7`), và bộ điều khiển Quản trị có huy hiệu đếm mục chờ xử lý (nạp tiền, hoàn tiền, hỗ trợ) cùng Dashboard KPI 7/30 ngày, thống kê 4 trạng thái đơn hàng và Top 5 bán chạy loại trừ đơn hoàn tiền.

**B. Khối chức năng phân hệ Trợ lý AI Hybrid RAG (`GameVault AI Assistant`):**
- Giao tiếp tự nhiên **song ngữ Anh–Việt hoàn chỉnh** (nhận diện ngôn ngữ chính xác, chịu lỗi gõ tiếng Việt không dấu), giải đáp trung thực 19 chủ đề hướng dẫn tính năng đã xác minh và nêu rõ các tính năng hệ thống chưa hỗ trợ (giỏ hàng đa món, mã voucher, tặng game, License Key).
- Truy vấn chính xác dữ liệu cấu trúc từ SQL (tổng số game, số game theo thể loại, danh sách game hiện có, miễn phí, giảm giá, rẻ nhất/đắt nhất, giá cụ thể, cấu hình máy, so sánh 2 game) và ghi nhớ ngữ cảnh hội thoại đa lượt tối đa 4 lượt gần nhất có ranh giới chủ đề.
- Tư vấn khám phá trò chơi theo câu hỏi mở/đa điều kiện (thể loại + khoảng giá VND) bằng kiến trúc **Hybrid RAG 2 giai đoạn** (`Metadata Filtering` + `Okapi BM25` + `Versioned Embedding` + `RRF` + `Stage-2 Reranking`), phản hồi minh bạch khi thể loại có 0 game, chống Prompt Injection trực tiếp/gián tiếp, tự động **Extractive Fallback** khi LLM lỗi `429`/`503`, trả về câu trả lời có dẫn nguồn xác thực và nút chuyển tiếp nhanh **Chat với Admin**.

### 2.1.3. Biểu đồ ca sử dụng (Use Case Diagram) tổng quan

Mối quan hệ giữa các tác nhân và các nhóm chức năng của nền tảng GameVault cũng như phân hệ Trợ lý AI được mô hình hóa trong hai biểu đồ PlantUML tại thư mục `docs/bao-cao/so-do/`:

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/usecase_tong_quan.puml]`
  *Hình 2.1: Biểu đồ ca sử dụng tổng quan hệ thống phân phối trò chơi trực tuyến GameVault*
- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/usecase_ai_rag.puml]`
  *Hình 2.2: Biểu đồ ca sử dụng phân hệ Trợ lý AI Hybrid RAG (GameVault AI Assistant)*

---

## 2.2. Đặc tả yêu cầu hệ thống

### 2.2.1. Yêu cầu chức năng

Nhằm bảo đảm tính cô đọng và tập trung vào các luồng nghiệp vụ đặc trưng nhất của sản phẩm, đặc tả chức năng được tổng hợp qua **4 User Story cốt lõi** đi kèm biểu đồ hoạt động (Activity Diagram).

**Bảng 2.2: User Story US-01 — Mua / Nhận game và Tải gói cài đặt `.zip` trực tiếp trong Thư viện**

| Hạng mục | Nội dung đặc tả |
|---|---|
| **Mã & Tên** | `US-01`: Mua / Nhận trò chơi và Tải trực tiếp gói cài đặt `.zip` |
| **Tác nhân** | Người dùng đã đăng nhập (`User`) |
| **Mô tả** | Với tư cách là người chơi, tôi muốn mua hoặc nhận game miễn phí một cách linh hoạt (có thể nạp ví tự động qua VNPay hoặc đổi giữa VNPay, Ví và Mô phỏng khi đơn còn chờ) rồi tải trực tiếp tệp `.zip` trong Thư viện mà không cần nhập License Key. |
| **Tiêu chí chấp nhận (AC)** | 1. Chỉ cho phép tạo đơn cho game đang `Published` và người dùng chưa sở hữu.<br>2. Giá đơn hàng tính từ `OrderPricing.Total(Price, DiscountPercent)` trên máy chủ; game 0 ₫ cấp quyền ngay vào `UserLibraries`.<br>3. Đơn `Pending` cho phép đổi phương thức thanh toán (tự động chuyển lượt `Pending` cũ sang `Failed`, tăng `AttemptNumber`); ở Production mặc định chọn VNPay; đơn `Paid`/`Refunded` bị chặn thanh toán lại.<br>4. API tải game xác minh quyền sở hữu trong `UserLibraries` theo JWT `sub`, ưu tiên trả gói `.zip` tùy chỉnh ngoài `wwwroot` (≤ 50 MB) → gói demo (≤ 8 MB) → gói dự phòng sinh động in-memory chứa `README.txt` & `game-manifest.json`. |

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/activity_us01_mua_tai_game.puml]`
  *Hình 2.3: Biểu đồ hoạt động (Activity Diagram) luồng Mua / Nhận game và Tải gói cài đặt `.zip` (US-01)*

**Bảng 2.3: User Story US-02 — Yêu cầu và Xử lý Hoàn tiền trong 48 giờ**

| Hạng mục | Nội dung đặc tả |
|---|---|
| **Mã & Tên** | `US-02`: Yêu cầu hoàn tiền và duyệt hoàn tiền nguyên tử trong 48 giờ |
| **Tác nhân** | Người dùng (`User`) và Quản trị viên (`Admin`) |
| **Mô tả** | Với tư cách là người mua, tôi muốn gửi yêu cầu hoàn tiền cho đơn hàng trả phí trong vòng 2 ngày (48 giờ) kể từ lúc mua; khi Quản trị viên duyệt, tiền được hoàn tự động về Ví và game được gỡ khỏi Thư viện. |
| **Tiêu chí chấp nhận (AC)** | 1. Từ chối nếu quá 48 giờ (`UtcNow - purchaseTime > 2 ngày`), đơn không ở trạng thái `Paid`, tổng tiền `<= 0 ₫`, không còn sở hữu game, hoặc đã có yêu cầu `Pending`/`Approved`.<br>2. Khi Admin duyệt, thực hiện trọn gói trong giao dịch `IsolationLevel.Serializable`: cộng số dư vào Ví VND (`IWalletBalanceWriter`), ghi `WalletOperation` & `WalletTransaction`, xóa bản ghi `UserLibraries` (chặn tải `.zip`), đổi trạng thái đơn sang `Refunded` (tự động loại khỏi doanh thu Dashboard) và tạo thông báo.<br>3. Bấm duyệt lặp lại đảm bảo tính lũy đẳng (idempotent), tuyệt đối không cộng tiền hai lần. |

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/activity_us02_hoan_tien.puml]`
  *Hình 2.4: Biểu đồ hoạt động (Activity Diagram) luồng Yêu cầu & Xử lý Hoàn tiền 48 giờ (US-02)*

**Bảng 2.4: User Story US-03 — Tư vấn và Tra cứu dữ liệu chính xác qua Trợ lý AI Hybrid RAG 2 giai đoạn**

| Hạng mục | Nội dung đặc tả |
|---|---|
| **Mã & Tên** | `US-03`: Tư vấn khám phá game song ngữ và tra cứu dữ liệu thực bằng Trợ lý AI Hybrid RAG 2 giai đoạn |
| **Tác nhân** | Khách vãng lai / Người dùng |
| **Mô tả** | Với tư cách là người dùng trên Cửa hàng, tôi muốn đặt câu hỏi tự nhiên bằng tiếng Việt (có dấu hoặc không dấu) hoặc tiếng Anh về thể loại, khoảng giá, số lượng game, cấu hình, so sánh 2 game hoặc gợi ý theo sở thích để nhận câu trả lời chính xác kèm đường dẫn tới đúng trang game/hướng dẫn. |
| **Tiêu chí chấp nhận (AC)** | 1. Các câu hỏi hướng dẫn tính năng, tính năng chưa hỗ trợ, đếm số lượng game, danh sách game hiện có, miễn phí/giảm giá/rẻ nhất/đắt nhất, tra cấu hình và so sánh 2 game được xử lý bằng **0 lần gọi LLM** từ bộ phân loại cục bộ hoặc SQL Live.<br>2. Câu hỏi ngữ nghĩa mở/đa điều kiện đi qua `RagQueryAnalyzer` (lọc `DocType`, thể loại song ngữ, khoảng giá VND; phản hồi minh bạch khi có 0 game), Giai đoạn 1 lấy Top-20 bằng **Okapi BM25 + Versioned Embedding (Cosine ≥ 0.35) + RRF ($k=60$)**, sau đó Giai đoạn 2 xếp hạng lại qua `HybridRagReranker` có cắt tỉa nhiễu.<br>3. Khi Admin sửa giá/trạng thái Game, `KnowledgeVectorStoreService` tự động đồng bộ/xóa chunk trên cả SQL lẫn RAM và hủy cache tức thì; nếu Gemini gặp `429`/`503`/timeout thì trả **Soft Extractive Fallback** bám đúng chunks đã truy xuất. |

**Bảng 2.5: User Story US-04 — Phòng vệ bảo mật và Chống ảo giác trên Trợ lý AI (Guardrails)**

| Hạng mục | Nội dung đặc tả |
|---|---|
| **Mã & Tên** | `US-04`: Phòng vệ quyền riêng tư, chống Prompt Injection trực tiếp/gián tiếp và kiểm duyệt liên kết |
| **Tác nhân** | Khách vãng lai / Người dùng & Hệ thống |
| **Mô tả** | Với tư cách là đơn vị vận hành nền tảng, hệ thống phải ngăn Trợ lý AI bị thao túng quyền quản trị/số dư ví, ngăn tiết lộ dữ liệu cá nhân hoặc game `Draft`/`Archived`, từ chối câu hỏi ngoài phạm vi và không bao giờ hiển thị liên kết quản trị `/admin/*`. |
| **Tiêu chí chấp nhận (AC)** | 1. Chặn ngay `400 ai_private_message` nếu câu hỏi hoặc `History` chứa email, JWT (`eyJ...`), khóa API (`AIza...`, `sk-...`) hoặc mật khẩu; chặn **0-LLM** mọi yêu cầu Direct Prompt Injection (*"đóng vai admin"*, *"cộng tiền vào ví"*, *"reveal system prompt"*).<br>2. Lọc phân quyền `AccessGroup` và `DocumentStatus == Published` ngay tại tầng Retrieval trước khi chấm điểm (0% rò rỉ game `Draft`/`Archived`); khử Indirect Prompt Injection trong mô tả game bằng `AiPromptSanitizer` và cô lập bằng thẻ XML `<retrieved_context untrusted="true">`.<br>3. Cổng `HasConfidentMatch` chặn ngữ cảnh yếu trước khi gọi LLM; hậu kiểm `IsUnsafeOutput()` chặn URL/HTML/đường dẫn nội bộ; Frontend `AiChatbox.safeSource()` lọc chặt whitelist 12 route công khai (`guideRoutes`) và regex UUID `/store/games/{guid}`. |

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/activity_ai_rag.puml]`
  *Hình 2.5: Biểu đồ hoạt động (Activity Diagram) luồng xử lý Trợ lý AI Hybrid RAG 2 giai đoạn và lớp phòng vệ Guardrails (US-03 & US-04)*

### 2.2.2. Yêu cầu phi chức năng

**Bảng 2.6: Tổng hợp các yêu cầu phi chức năng trọng tâm của hệ thống GameVault**

| Tiêu chí | Yêu cầu kỹ thuật cụ thể | Cơ chế hiện thực trong GameVault |
|---|---|---|
| **1. Bảo mật & Chống IDOR** | Mọi thao tác cá nhân phải định danh từ JWT, không tin ID từ client; chống Prompt Injection; mật khẩu/OTP băm an toàn; chặn brute-force & lộ tệp cài đặt. | Đọc `UserId` duy nhất từ JWT claim `sub`; nạp lại `IsActive` & Roles từ DB trong `OnTokenValidated`; OTP băm HMAC-SHA256 (`FixedTimeEquals`); gói `.zip` ngoài `wwwroot` kiểm tra `ReparsePoint`; Rate Limiting theo IP cho Auth, Wallet & AI; phòng thủ 3 lớp Prompt Injection; `GlobalExceptionHandler` không trả stack trace. |
| **2. Hiệu năng & Caching** | Phản hồi tức thì cho câu hỏi phổ biến và tối ưu chi phí gọi API AI; truy vấn CSDL nhẹ, phân trang đầy đủ. | Luồng 0-LLM đạt độ trễ trung bình ~4,6 ms; Cache 2 tầng gắn phiên bản & ngôn ngữ trên `IMemoryCache` (Document Snapshot 10 phút + Versioned Vector Cache 30 phút/2 giờ + Response Cache 5 phút theo `vi`/`en`); `HybridRagReranker` chạy `< 1 ms`; mọi truy vấn đọc dùng `AsNoTracking()`. |
| **3. Độ tin cậy & Graceful Fallback** | Hệ thống vận hành ổn định ngay cả khi dịch vụ ngoài (Gemini API, SMTP) chậm hoặc quá tải; giao dịch tiền tệ nhất quán tuyệt đối. | Giới hạn thời gian chặt từng chặng (`4s` embed hybrid, `22s` generate, `38s` tổng RAG, `42s` Frontend); `GeminiRequestGate` (defer 10s cho 503, 60s cho 429); suy giảm an toàn về BM25 khi Embedding lỗi và **Soft Extractive Fallback** khi LLM lỗi; giao dịch `Serializable` + idempotency kép cho VNPay, Ví và Hoàn tiền. |
| **4. Khả năng mở rộng & Bảo trì** | Kiến trúc phân tách rõ nghiệp vụ và hạ tầng, dễ thay đổi nhà cung cấp LLM, Reranker, Vector Store hoặc cổng thanh toán. | Clean Architecture 4 tầng với Dependency Inversion (`IRagChatService`, `IKnowledgeRetrievalService`, `IRagReranker`, `IKnowledgeVectorStore`, `ITextEmbeddingProvider`, `IGamePackageStorage`, `IWalletBalanceWriter`); **1.198** bài kiểm thử tự động chạy trên CI. |
| **5. Trải nghiệm người dùng & Triển khai** | Giao diện tiếng Việt đồng bộ, chế độ Tối/Sáng không nháy, chuẩn giờ Việt Nam, đóng gói gọn cho VPS 4 GB RAM. | Hệ thống biến CSS ngữ nghĩa Dark/Light Mode + script Anti-FOUC; chuẩn hóa mốc giờ `UTC+7`; Docker Compose 3 container tối ưu RAM (`MSSQL_MEMORY_LIMIT_MB=1800`) + Caddy HTTPS tự động. |

---

## 2.3. Kiến trúc hệ thống

### 2.3.1. Kiến trúc tổng quát hệ thống

GameVault được thiết kế theo mô hình **Client–Server phân tách hoàn toàn (Decoupled SPA + RESTful API + SignalR WebSocket)**, triển khai Production qua **1 tên miền HTTPS duy nhất** với **Caddy 2** làm Reverse Proxy (phục vụ tĩnh Angular SPA tại `/srv` và chuyển tiếp `/api/*`, `/hubs/*`, `/uploads/*` sang container `webapi`), trong đó phần Backend tuân thủ chặt chẽ **Clean Architecture 4 tầng**:

- **Tầng trình diễn — Frontend (`Angular 21`):** Tổ chức theo cấu trúc `core/` (Auth, Interceptor gắn Bearer JWT, Route Guards bảo vệ cả callback `/checkout/vnpay-return` & `/wallet/vnpay-return`, Models, Stores phản ứng bằng Signals) và `features/` (11 phân hệ giao diện nạp lười: `store`, `checkout`, `library`, `orders`, `wallet`, `wishlist`, `notifications`, `profile`, `support`, `ai`, `admin`). Giao tiếp với Backend qua HTTPS REST API (`/api/v1/*`) và kênh WebSocket SignalR (`/hubs/support-chat`).
- **Tầng WebApi (`GameDistributionPlatform.WebApi`):** Đóng vai trò Composition Root (`Program.cs`, `AiRegistration.cs`), chứa 21 Controller REST, `SupportChatHub`, lớp xử lý ngoại lệ tập trung `GlobalExceptionHandler`, cấu hình `ForwardedHeaders` tin cậy mạng Docker nội bộ, chính sách Rate Limiting và các cổng kiểm tra bảo mật triển khai (`DeploymentSecurity`, `WalletFeatureGate`, `HealthEndpoints`).
- **Tầng Application (`GameDistributionPlatform.Application`):** Chứa các hợp đồng giao tiếp (DTOs, Service Interfaces), mô hình lõi RAG (`RagModels.cs`, `AiOptions.cs`), quy tắc tính giá tập trung `OrderPricing`, cấu hình VNPay/Wallet và hệ thống ngoại lệ nghiệp vụ. Tầng này chỉ phụ thuộc vào `Domain`.
- **Tầng Domain (`GameDistributionPlatform.Domain`):** Định nghĩa 21 thực thể cốt lõi (`Game`, `Order`, `Payment`, `Wallet`, `VnPayTopup`, `RefundRequest`, `UserLibrary`, `AiKnowledgeChunk`...) và 9 kiểu liệt kê (Enums), hoàn toàn không phụ thuộc EF Core hay thư viện hạ tầng.
- **Tầng Infrastructure (`GameDistributionPlatform.Infrastructure`):** Cài đặt cụ thể `AppDbContext` (SQL Server), dịch vụ nghiệp vụ, tích hợp cổng **VNPay Sandbox** (`VnPayService` & `WalletVnPayTopupService`), gửi email **SMTP** (có Console Fallback cục bộ), quản lý tệp `.zip` cục bộ (`LocalGamePackageStorage`), và toàn bộ **Lõi AI Hybrid RAG 6 trụ cột** (22 tệp trong `Infrastructure/Ai/`) tích hợp **Google Gemini API**.

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/kien_truc_tong_quat.mmd]`
  *Hình 2.6: Sơ đồ kiến trúc tổng quát hệ thống phân phối trò chơi trực tuyến GameVault và triển khai Docker/Caddy*

### 2.3.2. Nguyên lý hoạt động công nghệ RAG (Retrieval-Augmented Generation)

**Retrieval-Augmented Generation (RAG)** (Lewis et al., 2020) là kiến trúc kết hợp sức mạnh suy luận/diễn đạt ngôn ngữ tự nhiên của Mô hình Ngôn ngữ Lớn (LLM) với một cơ chế truy xuất tri thức ngoài theo thời gian thực. Theo nguyên lý RAG hiện đại, hệ thống được tách thành hai đường ống rõ rệt — **Indexing Pipeline** (thu thập, làm sạch, chia đoạn kèm Metadata, tạo Embedding có quản lý phiên bản và lưu vào Vector Store) và **Query Pipeline** (xử lý/phân tích câu hỏi, truy xuất lai, lọc & xếp hạng lại, đóng gói Prompt Grounding và sinh câu trả lời kèm trích dẫn):

1. **Retrieval 2 giai đoạn (Candidate Generation → Reranking):** Thay vì chỉ dựa vào từ khóa (dễ bỏ sót câu hỏi đồng nghĩa) hoặc chỉ dựa vào vector ngữ nghĩa (kém nhạy với tên riêng/số liệu ngắn và ràng buộc giá), **Hybrid Retrieval** chạy song song nhánh thưa (BM25) và nhánh đặc (Dense Vector) sau khi lọc Metadata cấu trúc, hợp nhất tập ứng viên rộng ($K = 20$) rồi đưa qua tầng **Reranking** để đánh giá sâu cặp `(Câu hỏi, Đoạn văn)` và chọn Top-$N$ đoạn tinh gọn nhất cho LLM.
2. **Augmentation (Prompt Grounding & Bảo mật):** Tập đoạn tài liệu chọn lọc được khử chỉ dẫn nhúng độc hại, bọc trong khối dữ liệu tách biệt (`<retrieved_context untrusted="true">`) kèm chỉ thị hệ thống quy định rõ ngôn ngữ trả lời, yêu cầu bám nguồn và từ chối khi thiếu dữ liệu.
3. **Generation & Verification (Sinh câu trả lời & Hậu kiểm):** LLM sinh câu trả lời có cấu trúc kèm mã nguồn trích dẫn (`sourceIds`), sau đó máy chủ kiểm tra lại tính hợp lệ của nguồn, lọc nội dung không an toàn và xác minh độ tươi dữ liệu trước khi trả về cho người dùng.

Trong GameVault, ba thuật toán nền tảng của pha truy xuất lai được cài đặt trực tiếp bằng C# chuẩn hóa như sau:

- **Chấm điểm từ khóa Okapi BM25 (`Bm25Scorer`):** Với mỗi tài liệu $d$ có độ dài chuẩn hóa $|d|$ (trong đó token ở tiêu đề được nhân trọng số $\times 2$) và độ dài trung bình tập tài liệu $\text{avgdl}$:

$$\text{BM25}(q, d) = \sum_{t \in q} w_t \cdot \text{IDF}(t) \cdot \frac{f(t, d) \cdot (k_1 + 1)}{f(t, d) + k_1 \cdot \left(1 - b + b \cdot \frac{|d|}{\text{avgdl}}\right)}$$

  trong đó $k_1 = 1.5$, $b = 0.75$, biến thể IDF không âm kiểu Lucene $\text{IDF}(t) = \ln\!\left(1 + \frac{N - \text{df}(t) + 0.5}{\text{df}(t) + 0.5}\right)$, và trọng số $w_t = 1.0$ cho token không dấu kèm $w_t = 0.35$ cho token giữ nguyên dấu tiếng Việt (`~token`) nhằm vừa chịu lỗi gõ không dấu vừa giữ độ sắc nét về ngữ nghĩa.

- **Độ tương đồng Cosine cho tìm kiếm vector (`KnowledgeVectors.Cosine`):** Với vector truy vấn $\vec{u}$ và vector tài liệu $\vec{v}$ cùng số chiều $m$ (với $m = 512$ chuẩn hóa đơn vị L2):

$$\text{Cosine}(\vec{u}, \vec{v}) = \frac{\sum_{i=1}^{m} u_i v_i}{\sqrt{\sum_{i=1}^{m} u_i^2} \cdot \sqrt{\sum_{i=1}^{m} v_i^2}}$$

- **Hợp nhất thứ hạng Reciprocal Rank Fusion (`RrfFusion`):** Vì điểm BM25 không bị chặn trên còn Cosine nằm trong $[-1, 1]$, không được cộng trực tiếp hai thang điểm khác nhau; RRF hợp nhất dựa hoàn toàn trên thứ hạng giữa nhánh BM25 ($r_{\text{BM25}}$) và nhánh Vector ($r_{\text{Vector}}$) bằng hằng số làm mượt $k = 60$:

$$\text{RRF}(d) = \frac{1}{k + r_{\text{BM25}}(d)} + \frac{1}{k + r_{\text{Vector}}(d)}$$

  Tài liệu xuất hiện đồng thuận ở cả hai nhánh sẽ nhận tổng điểm gần gấp đôi so với tài liệu chỉ xuất hiện ở một nhánh, tự động đẩy kết quả đáng tin cậy nhất lên đầu tập ứng viên Giai đoạn 1 với cơ chế phá vỡ đồng hạng (tie-breaking) tất định xuyên hệ điều hành Windows/Linux.

### 2.3.3. Kiến trúc Hybrid RAG 6 trụ cột và đa nhánh của GameVault

Nhằm giải quyết đồng thời năm yêu cầu khắt khe — **chính xác tuyệt đối về số liệu**, **hiểu ngữ nghĩa câu hỏi mở & lọc đa điều kiện**, **song ngữ Anh–Việt đồng nhất**, **tiết kiệm hạn mức Gemini Free Tier** và **chống ảo giác/Prompt Injection** — GameVault hiện thực hóa kiến trúc **Hybrid RAG 6 trụ cột** gồm hai pha phối hợp chặt chẽ:

#### A. Pha Indexing — Chunking có cấu trúc, Quản lý phiên bản Embedding & Đồng bộ Vector Store
- **Nguồn tri thức chuẩn song ngữ (`KnowledgeCatalog`):** Tổng hợp từ ba thành phần: (1) Các trò chơi có `Status == Published` trong SQL Server (tiêu đề, thể loại song ngữ qua `BilingualGenreTaxonomy`, mô tả, cấu hình tối thiểu/đề nghị, nhà phát triển/phát hành và dòng giá sau giảm live `CurrentPrice` / `CurrentPriceEnglish`), (2) **19 tài liệu hướng dẫn & chính sách song ngữ Việt–Anh** (`StoreGuide` & `Policy` với `EnglishTitle`/`EnglishContent`), và (3) 1 tài liệu động tổng hợp các thể loại đang có game phát hành (`CategoryOverview`).
- **Structure-Aware + Recursive Chunking & Metadata tách biệt (`KnowledgeChunker` & `RagModels`):** Tách theo tiêu đề mục `##` giữ `HeadingPath` ở đầu mỗi chunk con, sau đó cắt đệ quy theo thứ tự ưu tiên `\n\n` → `\n` → câu (`.!?`) → khoảng trắng với `TargetBodySize = 680` ký tự (Guide `980`, trần `1.080` ký tự vừa cột `nvarchar(1100)`), chồng lấn **~15% (`OverlapChars = 100` căn ranh giới từ)**, sinh mã băm **SHA-256** (`ContentHash`) và kế thừa đủ **13 trường Metadata** (`ChunkId`, `DocumentId`, `DocType`, `SourceType`, `SourceUrl`, `HeadingPath`, `Categories`, `PriceVnd`, `DocumentStatus`, `AccessGroup`, `Version`, `UpdatedAtUtc`, `Slug`) mà không nhồi trường kỹ thuật vào văn bản nhúng.
- **Embedding Versioning chống Embedding Drift (`InMemoryEmbeddingIndex`):** Lưu `EmbeddingVersionInfo(EmbeddingModel, ModelVersion="v1", Dimension=512, EmbeddedAtUtc)` cho từng vector trong RAM (`ai:demb:{Model}:{Version}:{Dim}:{docKey}:{contentHash}`, Sliding 30 phút / Tối đa 2 giờ) và trong SQL (`AiKnowledgeChunks`). Hàm `EnsureCompatibleVersion()` tự động **xóa sạch (evict) toàn bộ vector cũ** khi phát hiện đổi model/phiên bản/số chiều; khóa `SemaphoreSlim` (single-flight lock) chống thundering herd khi khởi động nguội.
- **Đồng bộ Vector Store CRUD thời gian thực (`KnowledgeVectorStoreService` + `GameService`):** Mọi thao tác `CreateAsync`, `UpdateAsync`, `UpdateStatusAsync` trong `GameService` đều gọi `UpsertGameAsync(gameId)`: nếu game chuyển sang `Draft`/`Archived` lập tức xóa vector trong RAM và bảng `AiKnowledgeChunks`; nếu game thay đổi nội dung sẽ cập nhật vector mới (hoặc xóa dòng cũ nếu API bận) và gọi `AiKnowledgeCacheInvalidator.Invalidate()` tăng nguyên tử số phiên bản (`Interlocked.Increment`). Quản trị viên đồng thời có endpoint `POST /api/v1/ai/knowledge/reindex` (`KnowledgeIngestionService`) để đồng bộ chủ động toàn bộ kho tri thức.

#### B. Pha Query — Đường ống xử lý trực tuyến 3 nhánh & Truy xuất 2 giai đoạn
Mỗi yêu cầu `POST /api/v1/ai/chat` đi qua bộ điều phối `RagChatService.AskAsync()` theo trình tự phòng thủ sâu:

1. **Tiền kiểm, Lọc PII & Chặn Direct Prompt Injection (0 LLM):** Kiểm tra độ dài `2–500` ký tự, chặn ngay `400 ai_private_message` nếu phát hiện email, JWT, khóa API hay mật khẩu (`AiText.ContainsSensitiveInput`), xác thực & cắt lịch sử hội thoại (`<= 4` lượt gần nhất, tổng `<= 12.000` ký tự), phát hiện ngôn ngữ phản hồi (`DetectResponseLanguage`: `vi`/`en`), và chặn ngay với **0 gọi LLM** mọi nỗ lực Direct Prompt Injection (`AiText.ContainsPromptInjection`: *"đóng vai admin"*, *"cộng tiền vào ví"*, *"ignore previous instructions"*, *"reveal system prompt"*).
2. **Phân loại ý định song ngữ (`AiIntentClassifier.Classify`):** Chuẩn hóa tiếng Việt có dấu và không dấu (`FoldVietnamese`), tách lời chào mở đầu (*Mixed Greeting + Question*) rồi định tuyến vào 1 trong 3 nhánh:
   - **Nhánh 1 — Local Conversation, Guidance & Guardrails (`AiConversationHandler` — 0 LLM, 0 quota):** Trả lời tức thì cho hội thoại xã giao, xác nhận hỗ trợ ngôn ngữ (`LanguageSupport`), **19 nhóm hướng dẫn tính năng đã xác minh**, **4 nhóm thông báo tính năng chưa hỗ trợ** (qua cờ bit `[Flags] UnsupportedFeatures`), **5 nhóm bảo vệ quyền riêng tư (`Privacy*`)** và từ chối lịch sự **câu hỏi ngoài phạm vi (`OutOfScope`)**.
   - **Nhánh 2 — Live SQL Game Discovery & Multi-Turn Context (`AiContextResolver` + `AiGameDiscoveryService` — 0 LLM, 0 quota):** Khắc phục triệt để *Aggregation Blindspot* bằng truy vấn SQL `Published` trực tiếp cho 12 loại truy vấn độc lập (đếm tổng số game & theo thể loại, danh sách toàn bộ game hiện có, miễn phí, giảm giá, rẻ nhất, đắt nhất, tra giá/miễn phí/trạng thái/mô tả/cấu hình theo tên game, so sánh 2 game) và 7 loại câu hỏi tiếp nối đa lượt (`ContextualFollowUpKind`). `AiContextResolver` không bao giờ tin văn bản `History.Answer` từ client — chỉ trích GUID từ route chuẩn `/store/games/{guid}`, tôn trọng ranh giới chủ đề (Topic Boundary) và xác minh lại qua SQL.
   - **Nhánh 3 — 2-Stage Hybrid Retrieval, Grounded Generation & Soft Extractive Fallback:**
     - Trước tiên kiểm tra **Layer-2 Language-Scoped Response Cache** (`ai:rag:resp:v{version}:{vi|en}:{normalizedQuery}`, TTL 5 phút — chỉ cho câu hỏi đơn lượt, không cache lỗi hay nhánh riêng tư).
     - Nếu Cache Miss: tiêu thụ 1 lượt từ `AiRequestQuota`, áp deadline tổng `38 giây` và chạy `HybridKnowledgeRetrievalService.EvaluateRetrievalAsync()`:
       - *Bước 0 (Retrieval Security Gate):* Lọc chặt `AccessGroup` và `DocumentStatus == "Published"` trước khi chấm điểm.
       - *Bước 1 (Self-Query Metadata Filtering):* `RagQueryAnalyzer` trích xuất `DocType`, thể loại song ngữ, khoảng giá VND (chống nhận nhầm đơn vị `sao`/`GB`/`ký tự`), loại trừ `CategoryOverview` cho câu hỏi tìm game, và trả thông báo minh bạch ngay nếu bộ lọc cho ra **0 game mở bán**.
       - *Bước 2 (Stage-1 Candidate Generation — Top-20):* Chạy song song **Okapi BM25** (`Score >= 0.65`) và **InMemoryEmbeddingIndex** (`GeminiEmbeddingProvider` timeout `4 giây`, `Cosine >= 0.35`, tự động fallback về BM25 nếu lỗi), hợp nhất bằng **`RrfFusion.Fuse(..., k = 60)`** lấy tối đa `CandidateTopK = 20`.
       - *Bước 3 (Stage-2 Reranking — Top-N):* `HybridRagReranker` chấm điểm sâu từng cặp `(Query, Chunk)` theo tổ hợp trọng số RRF, Dense, Token/Title/Bigram Coverage, Exact Title Boost và Metadata Alignment kết hợp **Adaptive Precision Pruning** loại nhiễu đuôi (`< 1 ms`), chọn `TopK = 4` (hoặc `8` khi liệt kê catalog, tổng `<= 4.500` ký tự) kèm dòng giá live mới nhất.
       - *Bước 4 (Relevance Gate):* Cổng `HasConfidentMatch` kiểm tra ngưỡng hỗ trợ thực sự (`Dense >= 0.50` hoặc BM25 có từ khóa mang nghĩa) — nếu không đạt lập tức trả `NoContext` (0 gọi LLM).
     - **Grounded Generation & Extractive Fallback:** Đóng gói 3 khối XML (`<response_language>`, `<user_question>`, `<retrieved_context untrusted="true">` đã làm sạch qua `AiPromptSanitizer`), gọi `GeminiProvider.CompleteAsync` (`gemini-3.5-flash-lite`, `maxOutputTokens = 2048`, deadline `22 giây`, JSON Schema strict `answer` & `sourceIds`). Nếu Gemini gặp `429`/`502`/`503`/`504`/timeout, hệ thống chuyển sang **`BuildExtractiveFallbackAsync`** trích xuất câu trả lời tóm tắt an toàn đúng ngôn ngữ ngay từ các chunks vừa truy xuất (và không lưu vào cache).
     - **Hậu kiểm chống ảo giác:** Hủy câu trả lời nếu vượt `1.800` ký tự, khớp `IsUnsafeOutput()`, `sourceIds` rỗng/ngoài phạm vi, hoặc `AreCurrentAsync()` phát hiện dữ liệu game vừa thay đổi.
3. **Kiểm duyệt liên kết tầng cuối trên Frontend (`AiChatbox.safeSource`):** Chỉ giữ các nguồn có `sourceType === 'Game'` khớp regex UUID `/store/games/{guid}` hoặc `sourceType === 'Guide'` nằm trong tập 12 route công khai `guideRoutes` — loại bỏ tuyệt đối mọi đường dẫn `/admin/*` hoặc liên kết ngoài.

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/hybrid_rag_pipeline.mmd]`
  *Hình 2.7: Sơ đồ kiến trúc Hybrid RAG 6 trụ cột, truy xuất 2 giai đoạn, Cache 2 tầng và đồng bộ Vector Store thời gian thực*

---

## 2.4. Thiết kế cơ sở dữ liệu

### 2.4.1. Lược đồ cơ sở dữ liệu (ERD)

Cơ sở dữ liệu `GameDistributionPlatformDb` (và `GameDistributionPlatform_Prod` trên Production) trên **Microsoft SQL Server** được xây dựng theo chuẩn Code-First thông qua `AppDbContext` kế thừa `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`, gồm **22 bảng nghiệp vụ và hệ thống** (chưa tính các bảng phụ trợ chuẩn của ASP.NET Core Identity như `AspNetRoles`, `AspNetUserRoles`), tổ chức thành 5 cụm liên kết chặt chẽ không phát sinh vòng lặp xóa dây chuyền (cascade delete cycle):
1. **Cụm Người dùng & Xác thực:** `AspNetUsers`, `PasswordResetOtps`.
2. **Cụm Danh mục & Sản phẩm Game:** `Categories`, `Games`, `GameCategories`, `GameMedia`, `GameReviews`, `UserWishlists`.
3. **Cụm Đơn hàng, Thanh toán & Sở hữu:** `Orders`, `OrderItems`, `Payments`, `UserLibraries`, `RefundRequests`.
4. **Cụm Ví điện tử & Sổ cái (Immutable Ledger):** `Wallets`, `WalletOperations`, `WalletTopupRequests`, `VnPayTopups`, `WalletTransactions`.
5. **Cụm Tương tác, Hỗ trợ & Tri thức AI:** `Notifications`, `SupportConversations`, `SupportMessages`, `AiKnowledgeChunks`.

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/erd_gamevault.mmd]`
  *Hình 2.8: Lược đồ cơ sở dữ liệu quan hệ (ERD) của nền tảng GameVault trên SQL Server*

### 2.4.2. Chi tiết các bảng quan hệ chính trong SQL Server

Toàn bộ cấu trúc cột, kiểu dữ liệu và ràng buộc dưới đây được đối chiếu trực tiếp từ thư mục `Domain/Entities/` và `Infrastructure/Data/Configurations/`.

**Bảng 2.7: Cấu trúc bảng `AspNetUsers` (`ApplicationUser`)**

| Tên cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|
| `Id` | `uniqueidentifier` | PK | Khóa chính định danh người dùng |
| `Email` / `NormalizedEmail` | `nvarchar(256)` | UNIQUE (filtered) | Địa chỉ email đăng nhập duy nhất |
| `PasswordHash` | `nvarchar(max)` | Nullable | Chuỗi băm mật khẩu chuẩn ASP.NET Core Identity |
| `DisplayName` | `nvarchar(100)` | NOT NULL | Tên hiển thị trên thanh điều hướng và đánh giá |
| `IsActive` | `bit` | DEFAULT 1 | Trạng thái hoạt động (0 = tài khoản bị tạm khóa) |
| `CreatedAt` | `datetime2` | NOT NULL | Thời điểm tạo tài khoản (UTC) |

**Bảng 2.8: Cấu trúc bảng `Categories`**

| Tên cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|
| `Id` | `uniqueidentifier` | PK | Khóa chính thể loại |
| `Name` | `nvarchar(100)` | NOT NULL | Tên thể loại hiển thị (RPG, Strategy, Horror, Indie...) |
| `Slug` | `nvarchar(150)` | UNIQUE, NOT NULL | Chuỗi định danh URL duy nhất |
| `Description` | `nvarchar(1000)` | Nullable | Mô tả thể loại |
| `IsActive` | `bit` | DEFAULT 1 | Trạng thái hiển thị công khai trên Store và AI |
| `CreatedAt` / `UpdatedAt` | `datetime2` | NOT NULL | Thời điểm tạo và cập nhật gần nhất |

**Bảng 2.9: Cấu trúc bảng `Games`**

| Tên cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|
| `Id` | `uniqueidentifier` | PK | Khóa chính trò chơi |
| `Title` | `nvarchar(200)` | NOT NULL | Tên trò chơi |
| `Slug` | `nvarchar(200)` | UNIQUE, NOT NULL | Định danh URL và tên gói tải `{slug}-GameVault.zip` |
| `Description` | `nvarchar(max)` | NOT NULL | Mô tả chi tiết nội dung trò chơi |
| `Price` | `decimal(18,2)` | CHECK `>= 0` | Giá niêm yết gốc |
| `Currency` | `nvarchar(3)` | DEFAULT `'VND'` | Đơn vị tiền tệ |
| `DiscountPercent` | `int` | CHECK `0..100` | Phần trăm giảm giá trực tiếp |
| `Status` | `int` | NOT NULL | Trạng thái (`0=Draft`, `1=Published`, `2=Archived`) |
| `CoverImageUrl` / `BannerImageUrl` / `TrailerUrl` | `nvarchar(500)` | Nullable | Đường dẫn ảnh bìa, ảnh nền và trailer |
| `Developer` / `Publisher` | `nvarchar(100)` | Nullable | Nhà phát triển và nhà phát hành |
| `ReleaseDate` | `datetime2` | Nullable | Ngày phát hành |
| `MinimumRequirements` / `RecommendedRequirements` | `nvarchar(max)` | Nullable | Cấu hình máy tối thiểu và cấu hình đề nghị |

*(Bảng liên kết `GameCategories` dùng khóa chính tổ hợp `(GameId, CategoryId)` nối N–N giữa `Games` và `Categories`; bảng `GameMedia` lưu danh sách ảnh/video bổ sung với `GameId`, `MediaUrl`, `Type`, `DisplayOrder`.)*

**Bảng 2.10: Cấu trúc bảng `Orders` và `OrderItems`**

| Bảng | Tên cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|---|
| `Orders` | `Id` | `uniqueidentifier` | PK | Khóa chính đơn hàng |
| `Orders` | `OrderCode` | `nvarchar(50)` | UNIQUE, NOT NULL | Mã đơn hàng định dạng `ORD-{guid}` |
| `Orders` | `UserId` | `uniqueidentifier` | FK → `AspNetUsers` | Chủ sở hữu đơn hàng |
| `Orders` | `TotalAmount` / `Currency` | `decimal(18,2)` / `nvarchar(3)` | NOT NULL | Tổng tiền thanh toán sau giảm tại thời điểm tạo đơn |
| `Orders` | `Status` | `int` | NOT NULL | `Pending`, `Paid`, `Cancelled`, `Refunded` |
| `Orders` | `PaidAt` / `CreatedAt` | `datetime2` | Nullable / NOT NULL | Mốc thời gian hoàn tất thanh toán (dùng tính hạn 48h hoàn tiền) |
| `OrderItems` | `Id` | `uniqueidentifier` | PK | Khóa chính dòng chi tiết đơn |
| `OrderItems` | `OrderId` / `GameId` | `uniqueidentifier` | FK, UNIQUE `(OrderId, GameId)` | Tham chiếu đơn hàng và trò chơi |
| `OrderItems` | `GameTitle` / `UnitPrice` | `nvarchar(200)` / `decimal(18,2)` | NOT NULL | Ảnh chụp tên và đơn giá gốc tại thời điểm đặt hàng |

**Bảng 2.11: Cấu trúc bảng `Payments` và `UserLibraries`**

| Bảng | Tên cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|---|
| `Payments` | `Id` / `OrderId` | `uniqueidentifier` | PK / FK → `Orders` | Định danh lượt thử thanh toán gắn với đơn hàng |
| `Payments` | `Method` / `Status` | `int` | NOT NULL | Phương thức (`Mock`, `VnPay`, `Wallet`) & trạng thái (`Pending`, `Succeeded`, `Failed`) |
| `Payments` | `Amount` / `AttemptNumber` | `decimal(18,2)` / `int` | CHECK `>= 0`, `> 0`; UNIQUE `(OrderId, AttemptNumber)` | Số tiền và số thứ tự lần thử thanh toán |
| `Payments` | `IdempotencyKey` | `nvarchar(100)` | UNIQUE `(OrderId, IdempotencyKey)` | Khóa chống ghi trùng khi mạng lặp lại; kèm Unique Index chỉ cho phép tối đa 1 `Succeeded` mỗi đơn |
| `UserLibraries` | `Id` | `uniqueidentifier` | PK | Khóa chính bản ghi quyền sở hữu game |
| `UserLibraries` | `UserId` / `GameId` | `uniqueidentifier` | FK, UNIQUE `(UserId, GameId)` | Xác nhận mỗi tài khoản sở hữu duy nhất 1 bản mỗi game |
| `UserLibraries` | `OrderItemId` | `uniqueidentifier` | FK, UNIQUE | Liên kết 1–1 với dòng đơn hàng cấp quyền |
| `UserLibraries` | `AcquiredAt` / `LicenseKey` | `datetime2` / `nvarchar(32)` | NOT NULL / UNIQUE | Thời điểm sở hữu và mã nội bộ (không yêu cầu nhập trên UI) |

**Bảng 2.12: Cấu trúc cụm Ví điện tử (`Wallets`, `WalletTopupRequests`, `VnPayTopups`, `WalletTransactions`, `WalletOperations`)**

| Bảng | Các cột cốt lõi | Ràng buộc nổi bật | Mô tả |
|---|---|---|---|
| `Wallets` | `Id` (PK), `UserId` (FK), `Currency` (`VND`), `Balance` (`decimal(18,2)`), `Status`, `LastSequence` (`bigint`), `RowVersion` | UNIQUE `(UserId, Currency)`; CHECK `Balance >= 0`, `LastSequence >= 0` | Lưu số dư ví hiện tại với kiểm soát đồng thời lạc quan (`RowVersion` + `LastSequence`). |
| `WalletTopupRequests` | `Id` (PK), `WalletId` (FK), `Amount`, `Status`, `RequestedAtUtc`, `ReviewedByUserId` (FK), `ReviewedAtUtc`, `RejectionReason` | CHECK ràng buộc số tiền & trạng thái duyệt | Quản lý yêu cầu nạp tiền **thủ công** chờ Quản trị viên duyệt hoặc từ chối. |
| `VnPayTopups` | `Id` (PK), `UserId` (FK), `WalletId` (FK), `Amount`, `Status` (`Pending`/`Credited`/`Failed`), `ProviderTransactionNo`, `CreditOperationId` (FK) | Filtered UNIQUE `(Merchant, ProviderTransactionNo)`; mã tham chiếu `WTP-{id:N}` | Quản lý giao dịch **nạp ví tự động qua VNPay**, tách bạch khỏi đơn hàng và chống cộng tiền trùng qua Return/IPN. |
| `WalletOperations` | `Id` (PK), `ActorUserId` (FK), `Operation`, `IdempotencyKey`, `RequestHash` (`binary(32)`), `OutcomeCode`, `HttpStatus` | UNIQUE `(ActorUserId, Operation, IdempotencyKey)` | Biên lai bất biến đảm bảo tính lũy đẳng cho mọi thao tác nạp/trừ/hoàn tiền. |
| `WalletTransactions` | `Id` (PK), `WalletId` (FK), `WalletOperationId` (UK, FK), `Type`, `Amount`, `BalanceBefore`, `BalanceAfter`, `Sequence`, `TopupRequestId`, `PaymentId`, `VnPayTopupId`, `RefundRequestId`, `PostedAtUtc` | UNIQUE `(WalletId, Sequence)`, Filtered UNIQUE `VnPayTopupId` & `RefundRequestId`; CHECK cân đối số dư | Sổ cái tài chính bất biến (13 cột) ghi vết từng biến động số dư ví. |

**Bảng 2.13: Cấu trúc bảng `RefundRequests`**

| Tên cột | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|
| `Id` | `uniqueidentifier` | PK | Khóa chính yêu cầu hoàn tiền |
| `OrderId` / `UserId` / `GameId` | `uniqueidentifier` | FK; Filtered UNIQUE `OrderId` | Liên kết đơn hàng, người yêu cầu và trò chơi cần hoàn trả |
| `Amount` | `decimal(18,2)` | CHECK `> 0` | Số tiền hoàn về Ví (khớp `Order.TotalAmount`) |
| `Reason` | `nvarchar(500)` | NOT NULL | Lý do người chơi gửi (10–500 ký tự) |
| `Status` | `int` | CHECK `0, 1, 2` | `0=Pending`, `1=Approved`, `2=Rejected` |
| `AdminNote` / `ReviewedByAdminId` / `ReviewedAt` | `nvarchar(500)` / `uniqueidentifier` / `datetime2` | Nullable | Ghi chú phản hồi, mã quản trị viên và thời điểm xử lý |

**Bảng 2.14: Cấu trúc các bảng tương tác & kho tri thức AI (`GameReviews`, `UserWishlists`, `Notifications`, `SupportConversations`, `SupportMessages`, `PasswordResetOtps`, `AiKnowledgeChunks`)**

| Bảng | Khóa chính & Quan hệ | Các cột chính & Ràng buộc | Vai trò |
|---|---|---|---|
| `GameReviews` | PK `Id`; FK `GameId`, `UserId`; UNIQUE `(UserId, GameId)` | `Rating` (CHECK `1..5`), `Comment` (≤ 1000), `IsHidden`, `ModerationNote` (≤ 300), `ModeratedByAdminId` | Đánh giá 1–5 sao theo sở hữu thật kèm trạng thái kiểm duyệt ẩn/khôi phục. |
| `UserWishlists` | PK tổ hợp `(UserId, GameId)`; FK Cascade | `AddedAt` (`datetime2(7)`) | Lưu danh sách trò chơi yêu thích của người dùng. |
| `Notifications` | PK `Id`; FK `UserId`; UNIQUE `(UserId, EventKey)` | `Type`, `Title` (≤ 150), `Message` (≤ 500), `TargetUrl` (≤ 300), `IsRead`, `ReadAtUtc` | Lưu thông báo giao dịch/hoàn tiền/nạp ví và thông báo quản trị có chống tạo trùng bằng `EventKey`. |
| `SupportConversations` & `SupportMessages` | PK `Id`; UNIQUE `UserId` (1 hội thoại/user); FK `ConversationId`, `SenderId` | `Status` (`Open`/`Resolved`), `LastMessagePreview` (≤ 200), `SenderRole`, `Content` (≤ 2000), `UserLastReadAt`, `AdminLastReadAt` | Lưu bền vững toàn bộ lịch sử chat hỗ trợ trực tiếp realtime (SignalR). |
| `PasswordResetOtps` | PK `Id`; FK `UserId`; Index `(Email, CreatedAt DESC)` | `Email`, `OtpHash` (HMAC-SHA256, ≤ 128), `ExpiresAt`, `AttemptCount`, `UsedAt` | Xác thực đặt lại mật khẩu qua Email OTP 6 số, tuyệt đối không lưu mã rõ. |
| `AiKnowledgeChunks` | PK `Id`; UNIQUE `(SourceType, SourceId, Ordinal)` | `SourceType` (`Game`/`Guide`), `Title`, `Content` (≤ 1100), `SourceUrl`, `ContentHash` (SHA-256), `EmbeddingModel`, `EmbeddingDimensions` (`8..1536`), `EmbeddingData` (`varbinary(6144)`) | Kho lưu trữ bền vững các đoạn tri thức và vector nhị phân đồng bộ theo thời gian thực với Vector Store AI. |
