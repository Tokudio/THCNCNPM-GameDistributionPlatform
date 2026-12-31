# CHƯƠNG 5: SẢN PHẨM VÀ KẾT LUẬN

## 5.1. Sản phẩm

Sản phẩm hoàn thiện **GameVault** là một ứng dụng web phân phối trò chơi số toàn diện bằng tiếng Việt (kèm Trợ lý AI song ngữ Anh–Việt), hỗ trợ đồng thời hai chế độ giao diện **Tối (Dark Mode)** và **Sáng (Light Mode)**, đồng bộ toàn bộ mốc thời gian theo múi giờ Việt Nam (`UTC+07:00`) và đã đóng gói sẵn sàng triển khai Production bằng **Docker Compose + Caddy HTTPS**.

### 5.1.1. Giao diện dành cho Khách hàng (Customer)

- **Trang chủ (`/store`) và Chế độ Tối/Sáng:** Trình bày banner trò chơi nổi bật, khu vực *Trò chơi nổi bật* và *Trò chơi mới đáng chú ý* với thẻ game đồng bộ hiển thị huy hiệu `-XX%`, giá gốc gạch ngang, giá sau giảm và nút yêu thích nhanh. Nút chuyển đổi Dark/Light Mode đặt ngay trên thanh điều hướng cùng hiển thị số dư Ví và chuông thông báo chưa đọc.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.1 – Giao diện Trang chủ GameVault ở chế độ Tối (Dark Mode) và chế độ Sáng (Light Mode)]`
- **Danh mục trò chơi (`/store/games`) và Chi tiết trò chơi (`/store/games/:id`):** Hỗ trợ tìm kiếm theo tên, lọc thể loại, sắp xếp và lọc khoảng giá tính chính xác theo **giá sau giảm**. Trang chi tiết hiển thị ảnh/video gallery, mô tả đầy đủ, bảng *Cấu hình máy yêu cầu* (Tối thiểu & Đề nghị), nút *Mua ngay* / *Nhận miễn phí* và khu vực *Đánh giá của người chơi* (1–5 sao).
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.2 – Giao diện Danh mục Cửa hàng (/store/games) với bộ lọc thể loại và khoảng giá sau giảm]`
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.3 – Giao diện Trang chi tiết trò chơi, cấu hình máy yêu cầu và đánh giá người chơi]`
- **Luồng Thanh toán (`/checkout/:id`, `/checkout/:id/payment`, `/checkout/:id/result`):** Gồm 2 bước rõ ràng (*Kiểm tra đơn hàng* → *Xác nhận thanh toán*), cho phép chọn hoặc linh hoạt chuyển đổi giữa **Cổng thanh toán VNPay**, **Ví của tôi** và **Thanh toán mô phỏng** (chỉ bật ở cục bộ; trên Production tự động chọn tab VNPay mặc định) trên các đơn `Pending` mà không bị khóa cứng phương thức.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.4 – Giao diện Trang Thanh toán (/checkout/:id/payment) hỗ trợ chuyển đổi VNPay / Ví / Mô phỏng]`
- **Thư viện của tôi (`/library`, `/library/:gameId`):** Hiển thị toàn bộ trò chơi đã sở hữu kèm nút **Tải game** cho phép tải trực tiếp tệp `{slug}-GameVault.zip` về máy mà không cần nhập License Key.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.5 – Giao diện Thư viện của tôi (/library) và tải trực tiếp gói cài đặt .zip]`
- **Lịch sử đơn hàng (`/orders`) & Yêu cầu hoàn tiền 48 giờ:** Lọc đơn theo trạng thái (*Thành công*, *Chờ thanh toán*, *Đã hoàn tiền*, *Thất bại*), tiếp tục thanh toán đơn đang chờ và gửi yêu cầu hoàn tiền kèm lý do (10–500 ký tự) đối với đơn đủ điều kiện trong vòng 48 giờ.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.6 – Giao diện Lịch sử đơn hàng (/orders) và hộp thoại Gửi yêu cầu hoàn tiền trong 48 giờ]`
- **Ví của tôi (`/wallet`), Hồ sơ cá nhân (`/profile`) & Hỗ trợ trực tiếp (`/support`):** Trang Ví hiển thị số dư VND, hai chế độ nạp tiền (**Nạp qua VNPay** tự động cộng số dư tức thì qua `/wallet/vnpay-return` và **Yêu cầu nạp tiền** thủ công chờ duyệt), gắn nhãn phân biệt kênh `VNPay` / `Thủ công` cùng sổ cái lịch sử giao dịch bất biến; trang Hồ sơ cho phép đổi tên hiển thị và đổi mật khẩu; trang Hỗ trợ kết nối SignalR WebSocket trò chuyện trực tiếp theo thời gian thực với Quản trị viên.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.7 – Giao diện Ví của tôi (/wallet) hiển thị số dư, nạp ví tự động VNPay, nạp thủ công và sổ cái giao dịch]`
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.8 – Giao diện Hồ sơ cá nhân (/profile) và Hỗ trợ trực tiếp realtime với Admin (/support)]`

### 5.1.2. Giao diện Trợ lý AI GameVault

Trợ lý AI (`AiChatbox`) hiển thị dưới dạng nút nổi góc phải dưới trên các trang Cửa hàng (`/store*`). Khi mở hộp thoại `<dialog>`, người dùng thấy 4 gợi ý câu hỏi nhanh, khung hội thoại hỗ trợ song ngữ Anh–Việt và ghi nhớ tối đa 4 lượt ngữ cảnh gần nhất, các thẻ liên kết nguồn đã qua kiểm duyệt whitelist (`[routerLink]`) mở thẳng tới trang game/hướng dẫn tương ứng, nút *Xóa hội thoại* và nút **Chat với Admin** chuyển thẳng sang kênh hỗ trợ trực tiếp `/support`.

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.9 – Giao diện Trợ lý AI GameVault (nút nổi, khung hội thoại song ngữ, chip liên kết nguồn và nút Chat với Admin)]`

### 5.1.3. Giao diện dành cho Quản trị viên (Admin)

Cổng quản trị (`/admin`) được bảo vệ bằng `roleGuard('Admin')` kiểm tra lại vai trò thực từ API, đi kèm thanh điều hướng bên trái hiển thị huy hiệu đếm thời gian thực và thông báo chuông tức thời khi có yêu cầu nạp tiền thủ công, yêu cầu hoàn tiền hoặc hội thoại hỗ trợ mới:

- **Dashboard Tổng quan (`/admin`):** Thống kê số lượng trò chơi, thể loại, người dùng, đơn hàng (hiển thị đầy đủ cả 4 trạng thái gồm `Đã hoàn tiền`), biểu đồ doanh thu theo khung **7 ngày / 30 ngày** và bảng **Top 5 trò chơi bán chạy** (đồng nhất chỉ tính đơn `Paid`, loại trừ hoàn toàn đơn `Refunded` và tiền nạp ví).
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.10 – Giao diện Dashboard Quản trị (/admin) với KPI 7/30 ngày, thống kê 4 trạng thái đơn hàng và Top 5 trò chơi bán chạy]`
- **Quản lý trò chơi (`/admin/games`) & Thể loại (`/admin/categories`):** Hiển thị thẻ KPI tóm tắt, hàng trò chơi kèm ảnh thumbnail, bộ lọc đầy đủ, biểu mẫu Thêm/Sửa trò chơi và khu vực **Upload / Xóa gói cài đặt `.zip`** (≤ 50 MB). Mọi thao tác cập nhật tự động kích hoạt `KnowledgeVectorStoreService` đồng bộ ngay cho Trợ lý AI.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.11 – Giao diện Quản lý trò chơi (/admin/games) và quản lý gói cài đặt .zip]`
- **Quản lý Đơn hàng, Hoàn tiền, Nạp tiền Ví, Người dùng, Đánh giá & Hỗ trợ:** Cho phép kiểm tra ảnh chụp đơn hàng, duyệt/từ chối yêu cầu hoàn tiền 48h, duyệt/từ chối yêu cầu nạp Ví thủ công, khóa/mở tài khoản người dùng, ẩn/khôi phục đánh giá vi phạm và trả lời trực tiếp người chơi qua SignalR.
  - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 5.12 – Giao diện Quản trị Đơn hàng, Hoàn tiền (/admin/refunds), Nạp tiền (/admin/wallet/topups) và Hỗ trợ (/admin/support)]`

---

## 5.2. Kết quả đạt được

### 5.2.1. Về mặt nghiên cứu & làm chủ công nghệ

- Làm chủ thiết kế và hiện thực hóa kiến trúc **Clean Architecture 4 tầng** trên **.NET 10 / ASP.NET Core Web API / EF Core 10** kết hợp **Angular 21 Standalone + Signals**, đồng thời đóng gói triển khai Production chuẩn hóa bằng **Docker Compose + Caddy 2 HTTPS** và **GitHub Actions CI**.
- Tự cài đặt và làm chủ trọn vẹn **6 trụ cột của hệ thống Hybrid RAG** bằng thuần C# mà không phụ thuộc vào framework hộp đen: (1) Structure-aware + Recursive Chunking (~15% overlap, `HeadingPath`, 13 trường Metadata tách biệt); (2) Embedding Versioning (`gemini-embedding-001` 512 chiều) chống Embedding Drift; (3) Đồng bộ Vector Store CRUD thời gian thực giữa SQL Server và RAM; (4) Định tuyến 0-LLM song ngữ Anh–Việt + Truy vấn SQL trực tiếp + Truy xuất 2 giai đoạn (`RagQueryAnalyzer` Metadata Filter + Okapi BM25 + Dense Cosine + RRF $k=60$ + `HybridRagReranker` có Adaptive Precision Pruning); (5) Prompt Grounding XML + JSON Schema (`gemini-3.5-flash-lite`), phòng vệ Direct/Indirect Prompt Injection, cổng `HasConfidentMatch` và Soft Extractive Fallback khi `429`/`503`; (6) Bộ đánh giá định lượng tự động có Ground Truth.
- Chứng minh bằng số liệu định lượng rõ ràng hiệu quả của từng kỹ thuật bổ sung qua **Ablation Study 4 cấu hình trên 30 truy vấn chuẩn** (`Recall@5: 81,16% → 97,10%`, `Precision@5: 30,00% → 70,51%` nhờ Metadata Filter + Stage-2 Reranking, `MRR = 0,9493`, `nDCG@5 = 0,9534`, bảo mật `6/6 = 100%`) và **Benchmark 48 truy vấn đa nhánh** (`LocalHitRate = 70,83%`, `Recall@3: 71,43% → 100,00%`, `MRR: 0,6310 → 0,9524`).

### 5.2.2. Về mặt sản phẩm thực tiễn

- Xây dựng hoàn chỉnh sản phẩm nền tảng phân phối game **GameVault** với đầy đủ **14 nhóm chức năng nghiệp vụ** khép kín cho Khách hàng và Quản trị viên, 22 bảng SQL Server có ràng buộc toàn vẹn chặt chẽ (12 Migrations, 0 lỗi pending model changes) và 21 nhóm REST API + SignalR Hub.
- Xử lý triệt để các bài toán thực tế khó trong phần mềm thương mại: tính toán giá sau giảm đồng nhất giữa Store–Checkout–AI, nạp ví tự động VNPay (`WTP-`) song song nạp thủ công, chuyển đổi linh hoạt phương thức thanh toán trên đơn `Pending`, sổ cái Ví bất biến chống cộng/trừ trùng, hoàn tiền nguyên tử 48 giờ, kiểm chuẩn doanh thu Dashboard loại trừ đơn hoàn tiền, tải tệp `.zip` bảo mật 3 tầng ngoài `wwwroot` và thông báo/chat hỗ trợ Admin realtime.
- Đạt chất lượng kỹ thuật cao với **1.198/1.198 bài kiểm thử tự động PASS (100%)** trải rộng cả Backend (`205` Infrastructure + `671` WebApi) và Frontend (`322` Vitest), bản build `Release` và `Production` đạt `0` lỗi, `0` secret rò rỉ và `0` URL `localhost` trong gói triển khai.

---

## 5.3. Hạn chế còn tồn tại

### 5.3.1. Hạn chế của phân hệ Trợ lý AI

- **Reranker hiện là mô hình heuristic đa đặc trưng bằng C# (`HybridRagReranker`), chưa dùng Cross-Encoder Transformer:** `HybridRagReranker` đạt tốc độ `< 1 ms`, không cần GPU và đã nâng `Precision@5` từ `30,00%` lên `70,51%`, nhưng chưa có cơ chế tương tác chéo giữa từng token như mô hình **Cross-Encoder** chuyên dụng (ví dụ `BAAI/bge-reranker-v2-m3`) nên còn hạn chế với các câu hỏi phủ định hoặc suy luận nhiều tầng phức tạp.
- **Chưa có thực nghiệm Ablation cho Chunking/Embedding thật và chưa đo RAGAS Answer Quality tự động:** Bộ thí nghiệm 30 câu hiện đã đối chứng đầy đủ 4 cấu hình tầng Retrieval nhưng dùng vector ngữ nghĩa mô phỏng để chạy CI ngoại tuyến tất định; chưa có bảng thực nghiệm so sánh nhiều mức `chunk_size`/`overlap`, chưa so sánh nhiều mô hình embedding thật trên cùng tập câu hỏi và chưa tích hợp khung đánh giá **Answer Quality (RAGAS: Faithfulness, Answer Relevance, chi phí token)** tự động trên câu trả lời sinh ra từ LLM thật.
- **Vector Store quét tuyến tính $O(N)$ (`MaxChunks = 192`) và `IMemoryCache` đơn máy chủ:** Kiến trúc kết hợp SQL Server (`AiKnowledgeChunks`) + chỉ mục RAM (`InMemoryEmbeddingIndex`) tối ưu cho quy mô cửa hàng vừa phải trên 1 VPS 4 GB RAM, nhưng chưa dùng chỉ mục tìm kiếm gần đúng **ANN (HNSW)** của Vector DB phân tán nên sẽ gặp giới hạn nếu kho game mở rộng lên hàng chục nghìn bản ghi hoặc chạy nhiều node WebApi song song.
- **Chưa áp dụng các kỹ thuật mở rộng bậc cao và SSE Streaming:** Hệ thống chưa triển khai `Multi-Query Retrieval`, `HyDE`, `Parent-Child Chunking`, `GraphRAG` và chưa hỗ trợ truyền câu trả lời từng phần (`SSE Streaming`) do cần chờ đủ JSON Schema để hậu kiểm chống ảo giác.
- **Phân quyền ở tầng Retrieval (`RagAccessGroup`) mới dừng ở mức công khai & phụ thuộc Gemini Free Tier:** Cơ chế lọc `AccessGroup` đã thiết kế sẵn và cách ly tuyệt đối game `Draft`/`Archived`, nhưng do `/api/v1/ai/chat` là endpoint công khai nên hiện chỉ sử dụng `RagAccessGroup.Public` (chưa có kho tài liệu phân vai riêng theo JWT `User`/`Admin`). Ngoài ra, ở khung giờ cao điểm Gemini Free Tier vẫn có thể phát sinh `429`/`503` (khi đó hệ thống chuyển sang bản Extractive Fallback chính xác về dữ kiện nhưng câu chữ khô hơn LLM tổng hợp) và tầng phân loại Regex có thể bỏ sót các cách diễn đạt sai chính tả quá nặng.

### 5.3.2. Hạn chế của nền tảng GameVault

- **Chưa có một số tính năng thương mại nâng cao:** Hệ thống hiện mua trực tiếp từng trò chơi, chưa triển khai giỏ hàng nhiều sản phẩm cùng lúc, hệ thống mã giảm giá/voucher/coupon hay tính năng mua tặng trò chơi (Gift) cho tài khoản bạn bè.
- **Cổng thanh toán thử nghiệm và một vài tinh chỉnh vận hành nhỏ:** Cổng VNPay hiện kết nối môi trường **VNPay Sandbox** phục vụ kiểm thử học thuật thay vì tài khoản doanh nghiệp thanh toán thật; phiên JWT cũ chưa thu hồi qua `SecurityStamp` khi đổi mật khẩu (theo đặc tả giữ nguyên phiên hợp lệ); và giới hạn nạp ví thủ công 24 giờ trong `WalletTopupService` hiện tính riêng với nạp VNPay (nhưng vẫn được bảo vệ bởi trần số dư ví 20 triệu VND).
- **Chưa có ứng dụng di động gốc (Native Mobile App):** Sản phẩm hiện triển khai dưới dạng Web SPA đáp ứng đa màn hình (Responsive Web), chưa phát triển ứng dụng riêng cho Android/iOS hay Desktop Launcher tự động cập nhật bản vá trò chơi.

---

## 5.4. Hướng phát triển tương lai

### 5.4.1. Nâng cấp AI & RAG

1. **Tích hợp Cross-Encoder Reranker & Bộ đánh giá RAGAS toàn diện:** Tận dụng interface `IRagReranker` đã trừu tượng hóa để cắm thêm mô hình **Cross-Encoder** (`BAAI/bge-reranker-v2-m3` qua ONNX Runtime hoặc microservice), đồng thời xây dựng batch pipeline đánh giá định kỳ trên LLM & Embedding thật bằng khung **RAGAS** (`Faithfulness`, `Answer Correctness`, chi phí token) và thực nghiệm tối ưu `chunk_size`/`overlap`.
2. **Chuyển đổi sang Vector Store phân tán có chỉ mục ANN (HNSW):** Khi danh mục mở rộng lên hàng nghìn trò chơi hoặc triển khai nhiều máy chủ WebApi, thay thế triển khai `IKnowledgeVectorStore` sang **Qdrant**, **PostgreSQL + `pgvector` (HNSW)** hoặc kiểu `VECTOR` của SQL Server 2025 kết hợp **Redis** phân tán để đồng bộ `CurrentVersion` trên toàn cụm.
3. **SSE Streaming, Phân quyền tài liệu theo JWT & Cá nhân hóa có kiểm soát:** Bổ sung truyền dòng **Server-Sent Events (SSE)** có vùng đệm kiểm duyệt, mở rộng `RagAccessGroup` kết hợp JWT (`User`/`Admin`) cho tài liệu nội bộ và cho phép người dùng đã đăng nhập hỏi đáp dữ liệu cá nhân hóa (như gợi ý theo Thư viện/Wishlist hoặc tra trạng thái đơn của chính mình) vẫn giữ nguyên tắc chống IDOR tuyệt đối.

### 5.4.2. Hoàn thiện nghiệp vụ & mở rộng vận hành

1. **Mở rộng tính năng thương mại:** Bổ sung Giỏ hàng mua nhiều trò chơi cùng lúc, hệ thống mã giảm giá / chiến dịch khuyến mãi theo thời gian, tính năng tặng game cho bạn bè và lưu trữ gói cài đặt dung lượng lớn trên Object Storage (AWS S3 / Cloudflare R2 / Azure Blob kèm Signed URL có thời hạn ngắn).
2. **Giám sát vận hành Production (Observability) & Thanh toán thực tế:** Tích hợp hệ thống thu thập log & metrics tập trung (OpenTelemetry / Prometheus / Grafana) trên cụm Docker Compose VPS, bổ sung hàng đợi gửi email bất đồng bộ cho SMTP, và tích hợp tài khoản doanh nghiệp VNPay Production khi đưa nền tảng vào khai thác thương mại.

---

# TÀI LIỆU THAM KHẢO

[1] P. Lewis, E. Perez, A. Piktus, F. Petroni, V. Karpukhin, N. Goyal, H. Küttler, M. Lewis, W.-t. Yih, T. Rocktäschel, S. Riedel, and D. Kiela, *"Retrieval-Augmented Generation for Knowledge-Intensive NLP Tasks,"* in *Advances in Neural Information Processing Systems (NeurIPS)*, vol. 33, pp. 9459–9474, 2020.

[2] S. Robertson and H. Zaragoza, *"The Probabilistic Relevance Framework: BM25 and Beyond,"* *Foundations and Trends in Information Retrieval*, vol. 3, no. 4, pp. 333–389, 2009.

[3] G. V. Cormack, C. L. A. Clarke, and S. Buettcher, *"Reciprocal Rank Fusion Outperforms Condorcet and Individual Rank Learning Methods,"* in *Proceedings of the 32nd International ACM SIGIR Conference on Research and Development in Information Retrieval (SIGIR '09)*, pp. 758–759, 2009.

[4] R. C. Martin, *Clean Architecture: A Craftsman's Guide to Software Structure and Design*. Prentice Hall, 2017.

[5] Microsoft Learn, *"ASP.NET Core Documentation (.NET 10) — Web API, Rate Limiting, SignalR, Identity & ProblemDetails,"* Microsoft Corporation, 2025–2026. [Online]. Available: https://learn.microsoft.com/en-us/aspnet/core/

[6] Microsoft Learn, *"Entity Framework Core Documentation (EF Core 10) — SQL Server Provider, Migrations & Transactions,"* Microsoft Corporation, 2025–2026. [Online]. Available: https://learn.microsoft.com/en-us/ef/core/

[7] Google AI for Developers, *"Gemini API Documentation — Text Generation (`gemini-3.5-flash-lite`), Structured Outputs & Embeddings (`gemini-embedding-001`),"* Google LLC, 2025–2026. [Online]. Available: https://ai.google.dev/gemini-api/docs

[8] Angular Team, *"Angular Documentation (v21) — Standalone Components, Signals, Routing & Testing with Vitest,"* Google LLC, 2025–2026. [Online]. Available: https://angular.dev/

[9] VNPay, *"Tài liệu kỹ thuật tích hợp Cổng thanh toán trực tuyến VNPay (Phiên bản 2.1.0 — Sandbox & HMAC-SHA512),"* Công ty Cổ phần Giải pháp Thanh toán Việt Nam. [Online]. Available: https://sandbox.vnpayment.vn/apis/

[10] OWASP Foundation, *"OWASP Top 10 for Large Language Model Applications & API Security Top 10 (IDOR, Prompt Injection, Output Handling),"* 2024–2025. [Online]. Available: https://owasp.org/

[11] Caddy Server & Docker Inc., *"Docker Compose Specification & Caddy 2 Automatic HTTPS Reverse Proxy Documentation,"* 2025–2026. [Online]. Available: https://caddyserver.com/docs/
