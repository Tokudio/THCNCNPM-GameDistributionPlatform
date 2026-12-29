# CHƯƠNG 5: SẢN PHẨM VÀ KẾT LUẬN

## 5.1. Sản phẩm

Sản phẩm hoàn thiện **GameVault** là một ứng dụng web phân phối trò chơi số toàn diện bằng tiếng Việt, hỗ trợ đồng thời hai chế độ giao diện **Tối (Dark Mode)** và **Sáng (Light Mode)**, đồng bộ toàn bộ mốc thời gian theo múi giờ Việt Nam (`UTC+07:00`).

### 5.1.1. Giao diện dành cho Khách hàng (Customer)

- **Trang chủ (`/store`) và Chế độ Tối/Sáng:** Trình bày banner trò chơi nổi bật, khu vực *Trò chơi nổi bật* và *Trò chơi mới đáng chú ý* với thẻ game đồng bộ hiển thị huy hiệu `-XX%`, giá gốc gạch ngang, giá sau giảm và nút yêu thích nhanh. Nút chuyển đổi Dark/Light Mode đặt ngay trên thanh điều hướng cùng hiển thị số dư Ví và chuông thông báo chưa đọc.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.1 – Giao diện Trang chủ GameVault ở chế độ Tối (Dark Mode) và chế độ Sáng (Light Mode)]`
- **Danh mục trò chơi (`/store/games`) và Chi tiết trò chơi (`/store/games/:id`):** Hỗ trợ tìm kiếm theo tên, lọc thể loại, sắp xếp và lọc khoảng giá tính chính xác theo **giá sau giảm**. Trang chi tiết hiển thị ảnh/video gallery, mô tả đầy đủ, bảng *Cấu hình máy yêu cầu* (Tối thiểu & Đề nghị), nút *Mua ngay* / *Nhận miễn phí* và khu vực *Đánh giá của người chơi* (1–5 sao).
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.2 – Giao diện Danh mục Cửa hàng (/store/games) với bộ lọc thể loại và khoảng giá sau giảm]`
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.3 – Giao diện Trang chi tiết trò chơi, cấu hình máy yêu cầu và đánh giá người chơi]`
- **Luồng Thanh toán (`/checkout/:id`, `/checkout/:id/payment`, `/checkout/:id/result`):** Gồm 2 bước rõ ràng (*Kiểm tra đơn hàng* → *Xác nhận thanh toán*), cho phép chọn hoặc linh hoạt chuyển đổi giữa **Cổng thanh toán VNPay**, **Ví của tôi** và **Thanh toán mô phỏng** trên các đơn `Pending` mà không bị khóa cứng phương thức.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.4 – Giao diện Trang Thanh toán (/checkout/:id/payment) hỗ trợ chuyển đổi VNPay / Ví / Mô phỏng]`
- **Thư viện của tôi (`/library`, `/library/:gameId`):** Hiển thị toàn bộ trò chơi đã sở hữu kèm nút **Tải game** cho phép tải trực tiếp tệp `{slug}-GameVault.zip` về máy mà không cần nhập License Key.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.5 – Giao diện Thư viện của tôi (/library) và tải trực tiếp gói cài đặt .zip]`
- **Lịch sử đơn hàng (`/orders`) & Yêu cầu hoàn tiền 48 giờ:** Lọc đơn theo trạng thái (*Thành công*, *Chờ thanh toán*, *Đã hoàn tiền*, *Thất bại*), tiếp tục thanh toán đơn đang chờ và gửi yêu cầu hoàn tiền kèm lý do (10–500 ký tự) đối với đơn đủ điều kiện trong vòng 48 giờ.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.6 – Giao diện Lịch sử đơn hàng (/orders) và hộp thoại Gửi yêu cầu hoàn tiền trong 48 giờ]`
- **Ví của tôi (`/wallet`), Hồ sơ cá nhân (`/profile`) & Hỗ trợ trực tiếp (`/support`):** Trang Ví hiển thị số dư VND, biểu mẫu gửi yêu cầu nạp tiền và sổ cái lịch sử giao dịch; trang Hồ sơ cho phép đổi tên hiển thị và đổi mật khẩu; trang Hỗ trợ kết nối SignalR WebSocket cho phép trò chuyện trực tiếp theo thời gian thực với Quản trị viên.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.7 – Giao diện Ví của tôi (/wallet) hiển thị số dư, tạo yêu cầu nạp tiền và sổ cái giao dịch]`
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.8 – Giao diện Hồ sơ cá nhân (/profile) và Hỗ trợ trực tiếp realtime với Admin (/support)]`

### 5.1.2. Giao diện Trợ lý AI GameVault

Trợ lý AI (`AiChatbox`) hiển thị dưới dạng nút nổi góc phải dưới trên các trang Cửa hàng (`/store*`). Khi mở hộp thoại `<dialog>`, người dùng thấy 4 gợi ý câu hỏi nhanh, khung hội thoại hỗ trợ ghi nhớ tối đa 4 lượt ngữ cảnh gần nhất, các thẻ liên kết nguồn đã qua kiểm duyệt whitelist (`[routerLink]`) mở thẳng tới trang game/hướng dẫn tương ứng, nút *Xóa hội thoại* và nút **Chat với Admin** chuyển thẳng sang kênh hỗ trợ trực tiếp `/support`.

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.9 – Giao diện Trợ lý AI GameVault (nút nổi, khung hội thoại, chip liên kết nguồn và nút Chat với Admin)]`

### 5.1.3. Giao diện dành cho Quản trị viên (Admin)

Cổng quản trị (`/admin`) được bảo vệ bằng `roleGuard('Admin')` kiểm tra lại vai trò thực từ API, đi kèm thanh điều hướng bên trái hiển thị huy hiệu đếm thời gian thực cho các tác vụ chờ xử lý (yêu cầu nạp tiền, yêu cầu hoàn tiền, hội thoại hỗ trợ đang mở):

- **Dashboard Tổng quan (`/admin`):** Thống kê số lượng trò chơi, thể loại, người dùng, đơn hàng, biểu đồ doanh thu theo khung **7 ngày / 30 ngày** và bảng **Top 5 trò chơi bán chạy** (tự động loại trừ các đơn đã hoàn tiền).
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.10 – Giao diện Dashboard Quản trị (/admin) với KPI 7/30 ngày và Top 5 trò chơi bán chạy]`
- **Quản lý trò chơi (`/admin/games`) & Thể loại (`/admin/categories`):** Hiển thị thẻ KPI tóm tắt, hàng trò chơi kèm ảnh thumbnail, bộ lọc đầy đủ, biểu mẫu Thêm/Sửa trò chơi và khu vực **Upload / Xóa gói cài đặt `.zip`** (≤ 50 MB). Mọi thao tác cập nhật tự động kích hoạt `AiKnowledgeCacheInvalidator` đồng bộ ngay cho Trợ lý AI.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.11 – Giao diện Quản lý trò chơi (/admin/games) và quản lý gói cài đặt .zip]`
- **Quản lý Đơn hàng, Hoàn tiền, Nạp tiền Ví, Người dùng, Đánh giá & Hỗ trợ:** Cho phép kiểm tra ảnh chụp đơn hàng, duyệt/từ chối yêu cầu hoàn tiền 48h, duyệt/từ chối yêu cầu nạp Ví, khóa/mở tài khoản người dùng, ẩn/khôi phục đánh giá vi phạm và trả lời trực tiếp người chơi qua SignalR.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.12 – Giao diện Quản trị Đơn hàng, Hoàn tiền (/admin/refunds), Nạp tiền (/admin/wallet/topups) và Hỗ trợ (`/admin/support`)]`

---

## 5.2. Kết quả đạt được

### 5.2.1. Về mặt nghiên cứu & làm chủ công nghệ

- Làm chủ thiết kế và hiện thực hóa kiến trúc **Clean Architecture 4 tầng** trên **.NET 10 / ASP.NET Core Web API / EF Core 10** kết hợp **Angular 21 Standalone + Signals**, bảo đảm tính phân tách rõ ràng, dễ bảo trì và dễ kiểm thử.
- Tự cài đặt và làm chủ toàn bộ lõi thuật toán **Hybrid RAG** bằng thuần C# mà không phụ thuộc vào các framework hộp đen: bộ phân loại ý định song ngữ chịu lỗi không dấu, thuật toán xếp hạng từ khóa **Okapi BM25 ($k_1=1.5, b=0.75$)**, chỉ mục vector trên bộ nhớ đệm tính **Cosine Similarity**, kỹ thuật hợp nhất thứ hạng **Reciprocal Rank Fusion (RRF, $k=60$)**, cơ chế **Graceful Fallback**, **Cache 2 tầng tự động hủy phiên bản** và **phòng vệ Guardrails đa tầng**.
- Áp dụng thành công phương pháp đánh giá định lượng RAG (`Recall@3`, `MRR`, `LocalHitRate`, `GuardrailAccuracy`) chứng minh sự cải thiện rõ rệt của Hybrid RAG (`Recall@3: 64,29% → 100,00%`, `MRR: 0,5952 → 0,8810`) so với truy xuất từ khóa đơn thuần.

### 5.2.2. Về mặt sản phẩm thực tiễn

- Xây dựng hoàn chỉnh sản phẩm nền tảng phân phối game **GameVault** với đầy đủ **14 nhóm chức năng nghiệp vụ** khép kín cho Khách hàng và Quản trị viên, 22 bảng SQL Server có ràng buộc toàn vẹn chặt chẽ và 21 nhóm REST API + SignalR Hub.
- Xử lý triệt để các bài toán thực tế khó trong phần mềm thương mại: tính toán giá sau giảm đồng nhất giữa Store–Checkout–AI, chuyển đổi linh hoạt phương thức thanh toán trên đơn `Pending`, sổ cái Ví bất biến chống cộng/trừ trùng, hoàn tiền nguyên tử 48 giờ, tải tệp `.zip` bảo mật 3 tầng ngoài `wwwroot` và chuyển tiếp mượt từ Trợ lý AI sang Chat hỗ trợ Admin realtime.
- Đạt chất lượng kỹ thuật cao với **1.128/1.128 bài kiểm thử tự động PASS (100%)** trải rộng cả Backend (`165` Infrastructure + `651` WebApi) và Frontend (`312` Vitest).

---

## 5.3. Hạn chế còn tồn tại

### 5.3.1. Hạn chế của phân hệ Trợ lý AI

- **Độ trễ khởi động nguội (Cold-Start) khi tạo vector tuần tự:** Trong `GeminiEmbeddingProvider.GenerateEmbeddingsAsync()`, khi bộ nhớ đệm vector đang rỗng hoàn toàn, hệ thống gọi API `embedContent` tuần tự cho từng tài liệu (và ngắt sớm nếu gặp lỗi/timeout) để tuân thủ giới hạn Gemini Free Tier; do đó lượt truy vấn ngữ nghĩa mở đầu tiên sau khi khởi động lại máy chủ có thể chậm hơn các lượt sau (dù luôn được giới hạn thời gian và có fallback an toàn về BM25).
- **Chưa hỗ trợ truyền phản hồi từng phần (SSE Streaming):** Phản hồi của nhánh LLM hiện chờ hoàn tất toàn bộ JSON Schema để chạy hậu kiểm chống ảo giác (`IsUnsafeOutput`, `AreCurrentAsync`) rồi mới trả về cho trình duyệt, nên người dùng thấy hiệu ứng *Đang tìm thông tin...* trong vài giây thay vì thấy từng từ xuất hiện dần.
- **Giới hạn `IMemoryCache` khi mở rộng đa máy chủ (Scale-out):** Bộ nhớ đệm vector và response cache hiện lưu trong tiến trình (`IMemoryCache`) cùng biến đếm phiên bản cục bộ (`AiKnowledgeCacheInvalidator`), tối ưu cho triển khai đơn máy chủ nhưng cần chuyển sang cache phân tán nếu chạy nhiều thực thể WebApi song song.

### 5.3.2. Hạn chế của nền tảng GameVault

- **Chưa có một số tính năng thương mại nâng cao:** Hệ thống hiện mua trực tiếp từng trò chơi, chưa triển khai giỏ hàng nhiều sản phẩm cùng lúc, hệ thống mã giảm giá/voucher/coupon hay tính năng mua tặng trò chơi (Gift) cho tài khoản bạn bè.
- **Môi trường gửi Email OTP cục bộ và thanh toán thử nghiệm:** Ở môi trường phát triển cục bộ khi chưa gắn máy chủ SMTP thực, mã OTP được ghi qua cơ chế Console Fallback; cổng thanh toán hiện kết nối môi trường **VNPay Sandbox** phục vụ kiểm thử học thuật thay vì tài khoản doanh nghiệp thanh toán thật.
- **Chưa có ứng dụng di động gốc (Native Mobile App):** Sản phẩm hiện triển khai dưới dạng Web SPA đáp ứng đa màn hình (Responsive Web), chưa phát triển ứng dụng riêng cho Android/iOS hay Desktop Launcher tự động cập nhật bản vá trò chơi.

---

## 5.4. Hướng phát triển tương lai

### 5.4.1. Nâng cấp AI & RAG

1. **Chuyển đổi sang Vector Store phân tán & bền vững:** Nhờ thiết kế theo chuẩn Dependency Inversion (`IKnowledgeRetrievalService`, `ITextEmbeddingProvider`), khi danh mục mở rộng lên hàng nghìn trò chơi hoặc triển khai nhiều máy chủ WebApi, hệ thống có thể nâng cấp mượt sang kiểu dữ liệu `VECTOR` của SQL Server 2025, PostgreSQL `pgvector` hoặc Qdrant kết hợp Redis Cache phân tán để đồng bộ `CurrentVersion` trên toàn cụm.
2. **Tối ưu trải nghiệm phản hồi với SSE Streaming & Semantic Intent Fallback:** Bổ sung truyền dòng Server-Sent Events (SSE) có vùng đệm kiểm duyệt an toàn cho nhánh sinh văn bản dài, đồng thời kết hợp bộ phân loại ngữ nghĩa nhẹ để xử lý thêm các câu hỏi ghép phức tạp ngoài bộ quy tắc regex.
3. **Cá nhân hóa có kiểm soát (Authenticated Tool-Calling):** Ở giai đoạn phát triển tiếp theo, có thể mở thêm luồng AI có xác thực JWT riêng biệt cho phép tư vấn gợi ý trò chơi dựa trên thể loại trong Thư viện/Wishlist của chính người dùng mà vẫn giữ chặt nguyên tắc chống IDOR.

### 5.4.2. Hoàn thiện nghiệp vụ & triển khai

1. **Mở rộng tính năng thương mại:** Bổ sung Giỏ hàng mua nhiều trò chơi cùng lúc, hệ thống mã giảm giá / chiến dịch khuyến mãi theo thời gian, tính năng tặng game cho bạn bè và tải tệp cài đặt dung lượng lớn thông qua Object Storage (như S3 / Azure Blob kèm Signed URL có thời hạn ngắn).
2. **Tự động hóa triển khai (CI/CD & Cloud Deployment):** Đóng gói hệ thống bằng Docker Compose, thiết lập pipeline GitHub Actions tự động chạy toàn bộ 1.128 test khi hợp nhất mã nguồn và triển khai lên môi trường đám mây với HTTPS thật, SMTP thật và giám sát nhật ký tập trung.

---

# TÀI LIỆU THAM KHẢO

[1] P. Lewis, E. Perez, A. Piktus, F. Petroni, V. Karpukhin, N. Goyal, H. Küttler, M. Lewis, W.-t. Yih, T. Rocktäschel, S. Riedel, and D. Kiela, *"Retrieval-Augmented Generation for Knowledge-Intensive NLP Tasks,"* in *Advances in Neural Information Processing Systems (NeurIPS)*, vol. 33, pp. 9459–9474, 2020.

[2] S. Robertson and H. Zaragoza, *"The Probabilistic Relevance Framework: BM25 and Beyond,"* *Foundations and Trends in Information Retrieval*, vol. 3, no. 4, pp. 333–389, 2009.

[3] G. V. Cormack, C. L. A. Clarke, and S. Buettcher, *"Reciprocal Rank Fusion Outperforms Condorcet and Individual Rank Learning Methods,"* in *Proceedings of the 32nd International ACM SIGIR Conference on Research and Development in Information Retrieval (SIGIR '09)*, pp. 758–759, 2009.

[4] R. C. Martin, *Clean Architecture: A Craftsman's Guide to Software Structure and Design*. Prentice Hall, 2017.

[5] Microsoft Learn, *"ASP.NET Core Documentation (.NET 10) — Web API, Rate Limiting, SignalR, Identity & ProblemDetails,"* Microsoft Corporation, 2025–2026. [Online]. Available: https://learn.microsoft.com/en-us/aspnet/core/

[6] Microsoft Learn, *"Entity Framework Core Documentation (EF Core 10) — SQL Server Provider, Migrations & Transactions,"* Microsoft Corporation, 2025–2026. [Online]. Available: https://learn.microsoft.com/en-us/ef/core/

[7] Google AI for Developers, *"Gemini API Documentation — Text Generation, Structured Outputs & Embeddings (`gemini-embedding-001`),"* Google LLC, 2025–2026. [Online]. Available: https://ai.google.dev/gemini-api/docs

[8] Angular Team, *"Angular Documentation (v21) — Standalone Components, Signals, Routing & Testing with Vitest,"* Google LLC, 2025–2026. [Online]. Available: https://angular.dev/

[9] VNPay, *"Tài liệu kỹ thuật tích hợp Cổng thanh toán trực tuyến VNPay (Phiên bản 2.1.0 — Sandbox & HMAC-SHA512),"* Công ty Cổ phần Giải pháp Thanh toán Việt Nam. [Online]. Available: https://sandbox.vnpayment.vn/apis/

[10] OWASP Foundation, *"OWASP Top 10 for Large Language Model Applications & API Security Top 10 (IDOR, Prompt Injection, Output Handling),"* 2024–2025. [Online]. Available: https://owasp.org/

