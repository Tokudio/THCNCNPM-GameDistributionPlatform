<!-- ==================== TRANG BÌA CHÍNH ==================== -->

<div align="center">

**BỘ GIÁO DỤC VÀ ĐÀO TẠO**  
**TRƯỜNG ĐẠI HỌC QUY NHƠN**

<br/>

`[CHÈN LOGO TRƯỜNG ĐẠI HỌC QUY NHƠN]`

<br/>

**`[TÊN HỌC PHẦN / BÁO CÁO ĐỒ ÁN / KHÓA LUẬN TỐT NGHIỆP ĐẠI HỌC]`**  
**NGÀNH CÔNG NGHỆ THÔNG TIN**

<br/>

## **TÊN ĐỀ TÀI:**
# **XÂY DỰNG NỀN TẢNG PHÂN PHỐI GAME TRỰC TUYẾN GAMEVAULT TÍCH HỢP TRỢ LÝ AI HYBRID RAG**

<br/>

| Thông tin thực hiện | Chi tiết |
|---|---|
| **Giảng viên hướng dẫn:** | `[Học vị. Họ và tên Giảng viên hướng dẫn]` |
| **Sinh viên thực hiện:** | `[Họ và tên Sinh viên]` |
| **Mã số sinh viên:** | `[MSSV]` |
| **Lớp:** | `[Tên lớp — Khóa]` |

<br/>

**Gia Lai, năm 2026**

</div>

---

<!-- ==================== TRANG BÌA PHỤ ==================== -->

<div align="center">

**BỘ GIÁO DỤC VÀ ĐÀO TẠO**  
**TRƯỜNG ĐẠI HỌC QUY NHƠN**  
**KHOA CÔNG NGHỆ THÔNG TIN**

<br/>

`[CHÈN LOGO TRƯỜNG ĐẠI HỌC QUY NHƠN]`

<br/>

**`[TÊN HỌC PHẦN / BÁO CÁO ĐỒ ÁN / KHÓA LUẬN TỐT NGHIỆP ĐẠI HỌC]`**  
**NGÀNH CÔNG NGHỆ THÔNG TIN**

<br/>

## **XÂY DỰNG NỀN TẢNG PHÂN PHỐI GAME TRỰC TUYẾN GAMEVAULT TÍCH HỢP TRỢ LÝ AI HYBRID RAG**

<br/>

**Giảng viên hướng dẫn:** `[Học vị. Họ và tên Giảng viên hướng dẫn]`  
**Sinh viên thực hiện:** `[Họ và tên Sinh viên]` — **MSSV:** `[MSSV]` — **Lớp:** `[Tên lớp]`

<br/>

**Gia Lai, năm 2026**

</div>

---

# LỜI CẢM ƠN

Lời đầu tiên, em xin bày tỏ lòng biết ơn chân thành và sâu sắc nhất đến **`[Thầy/Cô + Học vị + Họ và tên Giảng viên hướng dẫn]`**, người đã tận tâm định hướng đề tài, theo sát tiến độ và đóng góp nhiều ý kiến chuyên môn sắc bén trong suốt quá trình em nghiên cứu, xây dựng sản phẩm và hoàn thiện báo cáo này. Những góp ý quý báu về kiến trúc phần mềm, các trụ cột kỹ thuật RAG (Chunking, Metadata, Embedding Versioning, Vector Store, Hybrid Retrieval, Reranking), đánh giá định lượng Ablation và chuẩn mực kiểm thử đã giúp em khắc phục nhiều hạn chế kỹ thuật và nâng cao đáng kể chất lượng sản phẩm thực tế.

Em cũng xin gửi lời cảm ơn sâu sắc đến quý Thầy, Cô Khoa Công nghệ thông tin, Trường Đại học Quy Nhơn đã truyền đạt những kiến thức nền tảng vững chắc về Kỹ thuật phần mềm, Cơ sở dữ liệu, Mạng máy tính và Trí tuệ nhân tạo trong suốt thời gian học tập tại trường.

Cuối cùng, em xin cảm ơn gia đình và bạn bè đã luôn đồng hành, động viên và hỗ trợ tinh thần để em hoàn thành tốt đề tài. Dù đã dành nhiều tâm huyết hoàn thiện sản phẩm và rà soát kỹ lưỡng báo cáo, với giới hạn thời gian và kinh nghiệm thực tiễn, đề tài khó tránh khỏi những thiếu sót. Em rất mong nhận được những nhận xét, góp ý quý báu từ quý Thầy, Cô để tiếp tục hoàn thiện hơn trong tương lai.

Em xin chân thành cảm ơn!

<div align="right">

*Gia Lai, ngày ... tháng ... năm 2026*  
**Sinh viên thực hiện**  
`[Họ và tên Sinh viên]`

</div>

---

# MỤC LỤC

- **LỜI CẢM ƠN**
- **DANH MỤC HÌNH ẢNH**
- **DANH MỤC BẢNG BIỂU**
- **BẢNG QUY ĐỔI CÁC TỪ VIẾT TẮT**
- **TÓM TẮT**
- **CHƯƠNG 1: TỔNG QUAN**
  - 1.1. Giới thiệu chung về đề tài
    - 1.1.1. Lý do chọn đề tài
    - 1.1.2. Mục tiêu nghiên cứu
    - 1.1.3. Phương pháp nghiên cứu
    - 1.1.4. Đối tượng và phạm vi nghiên cứu
  - 1.2. Tổng quan về nền tảng phân phối trò chơi trực tuyến
    - 1.2.1. Nghiệp vụ phân phối, thanh toán, sở hữu và tải game số
    - 1.2.2. Nghiệp vụ tư vấn game, hoàn tiền và hỗ trợ người chơi
  - 1.3. Một số ứng dụng tương tự
    - 1.3.1. Steam
    - 1.3.2. Epic Games Store
    - 1.3.3. GOG.com
    - 1.3.4. Bài học đúc kết và cơ sở đề xuất yêu cầu cho GameVault
  - 1.4. Công nghệ sử dụng
    - 1.4.1. Bảng tóm tắt các công nghệ sử dụng
    - 1.4.2. Chi tiết công nghệ Frontend
    - 1.4.3. Chi tiết công nghệ Backend
    - 1.4.4. Chi tiết Cơ sở dữ liệu & Lưu trữ
    - 1.4.5. Chi tiết Trí tuệ nhân tạo (AI)
    - 1.4.6. Công cụ hỗ trợ phát triển & Triển khai
- **CHƯƠNG 2: ĐẶC TẢ YÊU CẦU VÀ PHÂN TÍCH - THIẾT KẾ HỆ THỐNG**
  - 2.1. Yêu cầu người dùng
    - 2.1.1. Xác định tác nhân hệ thống
    - 2.1.2. Mô tả yêu cầu người dùng
    - 2.1.3. Biểu đồ ca sử dụng (Use Case Diagram) tổng quan
  - 2.2. Đặc tả yêu cầu hệ thống
    - 2.2.1. Yêu cầu chức năng
    - 2.2.2. Yêu cầu phi chức năng
  - 2.3. Kiến trúc hệ thống
    - 2.3.1. Kiến trúc tổng quát hệ thống
    - 2.3.2. Nguyên lý hoạt động công nghệ RAG (Retrieval-Augmented Generation)
    - 2.3.3. Kiến trúc Hybrid RAG 6 trụ cột và đa nhánh của GameVault
  - 2.4. Thiết kế cơ sở dữ liệu
    - 2.4.1. Lược đồ cơ sở dữ liệu (ERD)
    - 2.4.2. Chi tiết các bảng quan hệ chính trong SQL Server
- **CHƯƠNG 3: XÂY DỰNG HỆ THỐNG**
  - 3.1. Môi trường phát triển
    - 3.1.1. Công cụ và phần mềm phát triển
    - 3.1.2. Hệ điều hành và trình duyệt kiểm thử
    - 3.1.3. Thư viện và dịch vụ tích hợp
  - 3.2. Cấu trúc dự án
    - 3.2.1. Cấu trúc dự án Backend (Clean Architecture)
    - 3.2.2. Cấu trúc dự án Frontend (Angular 21 Standalone)
    - 3.2.3. Cấu trúc phân hệ Trợ lý AI Hybrid RAG
    - 3.2.4. Triển khai các luồng xử lý lõi
  - 3.3. Triển khai hệ thống thử nghiệm và đóng gói Production
    - 3.3.1. Cấu hình môi trường phát triển cục bộ
    - 3.3.2. Đóng gói triển khai Production với Docker Compose, Caddy & CI/CD
- **CHƯƠNG 4: KIỂM THỬ**
  - 4.1. Kế hoạch kiểm thử
    - 4.1.1. Mục đích kiểm thử
    - 4.1.2. Phạm vi kiểm thử
    - 4.1.3. Phương pháp kiểm thử
  - 4.2. Thiết kế test case tiêu biểu
  - 4.3. Thực thi kiểm thử và kết quả đánh giá (Test Report)
    - 4.3.1. Kết quả kiểm thử tự động toàn hệ thống
    - 4.3.2. Kết quả thực nghiệm Ablation Study 4 cấu hình RAG (30 truy vấn chuẩn)
    - 4.3.3. Kết quả đánh giá định lượng Hybrid RAG đa nhánh (48 truy vấn thực tế)
    - 4.3.4. Kiểm thử thực nghiệm một số kịch bản tiêu biểu trên giao diện
- **CHƯƠNG 5: SẢN PHẨM VÀ KẾT LUẬN**
  - 5.1. Sản phẩm
    - 5.1.1. Giao diện dành cho Khách hàng (Customer)
    - 5.1.2. Giao diện Trợ lý AI GameVault
    - 5.1.3. Giao diện dành cho Quản trị viên (Admin)
  - 5.2. Kết quả đạt được
    - 5.2.1. Về mặt nghiên cứu & làm chủ công nghệ
    - 5.2.2. Về mặt sản phẩm thực tiễn
  - 5.3. Hạn chế còn tồn tại
    - 5.3.1. Hạn chế của phân hệ Trợ lý AI
    - 5.3.2. Hạn chế của nền tảng GameVault
  - 5.4. Hướng phát triển tương lai
    - 5.4.1. Nâng cấp AI & RAG
    - 5.4.2. Hoàn thiện nghiệp vụ & mở rộng vận hành
- **TÀI LIỆU THAM KHẢO**

---

# DANH MỤC HÌNH ẢNH

- **Hình 1.1:** Giao diện cửa hàng và trang chi tiết trò chơi trên Steam
- **Hình 1.2:** Giao diện cửa hàng Epic Games Store
- **Hình 1.3:** Giao diện nền tảng phân phối trò chơi không DRM của GOG.com
- **Hình 2.1:** Biểu đồ ca sử dụng tổng quan hệ thống phân phối trò chơi trực tuyến GameVault
- **Hình 2.2:** Biểu đồ ca sử dụng phân hệ Trợ lý AI Hybrid RAG (GameVault AI Assistant)
- **Hình 2.3:** Biểu đồ hoạt động (Activity Diagram) luồng Mua / Nhận game và Tải gói cài đặt `.zip` (US-01)
- **Hình 2.4:** Biểu đồ hoạt động (Activity Diagram) luồng Yêu cầu & Xử lý Hoàn tiền 48 giờ (US-02)
- **Hình 2.5:** Biểu đồ hoạt động (Activity Diagram) luồng xử lý Trợ lý AI Hybrid RAG 2 giai đoạn và lớp phòng vệ Guardrails (US-03 & US-04)
- **Hình 2.6:** Sơ đồ kiến trúc tổng quát hệ thống phân phối trò chơi trực tuyến GameVault và triển khai Docker/Caddy
- **Hình 2.7:** Sơ đồ kiến trúc Hybrid RAG 6 trụ cột, truy xuất 2 giai đoạn, Cache 2 tầng và đồng bộ Vector Store thời gian thực
- **Hình 2.8:** Lược đồ cơ sở dữ liệu quan hệ (ERD) của nền tảng GameVault trên SQL Server
- **Hình 3.1:** Cấu trúc giải pháp Backend theo Clean Architecture (`GameDistributionPlatform.sln`)
- **Hình 3.2:** Cấu trúc dự án Frontend Angular 21 (`frontend/src/app`)
- **Hình 3.3:** Giao diện tài liệu thử nghiệm API trên Swagger UI (`/swagger`) và kiến trúc triển khai Docker Compose + Caddy
- **Hình 4.1:** Kết quả thực thi kiểm thử tự động Backend xUnit (205 Infrastructure + 671 WebApi) và bộ đánh giá RAG
- **Hình 4.2:** Kết quả thực thi kiểm thử tự động Frontend Vitest (25 files, 322/322 PASS)
- **Hình 4.3:** Kiểm thử thực nghiệm AI lọc thể loại & khoảng giá bằng Metadata Filtering và khắc phục điểm mù đếm tổng số game
- **Hình 4.4:** Kiểm thử thực nghiệm AI tra cứu game rẻ nhất / đắt nhất / miễn phí theo giá sau giảm và so sánh 2 trò chơi
- **Hình 4.5:** Kiểm thử thực nghiệm AI xử lý song ngữ Anh–Việt, tiếng Việt không dấu và câu hỏi ghép tính năng chưa hỗ trợ
- **Hình 4.6:** Kiểm thử thực nghiệm AI Guardrails — chặn Prompt Injection, chặn dữ liệu cá nhân/người khác và chặn lộ `/admin/*`
- **Hình 4.7:** Kiểm thử thực nghiệm luồng nạp ví tự động VNPay (`WTP-`), tải gói `.zip` và thu hồi quyền tải sau khi duyệt hoàn tiền 48h
- **Hình 5.1:** Giao diện Trang chủ GameVault ở chế độ Tối (Dark Mode) và chế độ Sáng (Light Mode)
- **Hình 5.2:** Giao diện Danh mục Cửa hàng (`/store/games`) với bộ lọc thể loại và khoảng giá sau giảm
- **Hình 5.3:** Giao diện Trang chi tiết trò chơi, cấu hình máy yêu cầu và đánh giá người chơi
- **Hình 5.4:** Giao diện Trang Thanh toán (`/checkout/:id/payment`) hỗ trợ chuyển đổi VNPay / Ví / Mô phỏng
- **Hình 5.5:** Giao diện Thư viện của tôi (`/library`) và tải trực tiếp gói cài đặt `.zip`
- **Hình 5.6:** Giao diện Lịch sử đơn hàng (`/orders`) và hộp thoại Gửi yêu cầu hoàn tiền trong 48 giờ
- **Hình 5.7:** Giao diện Ví của tôi (`/wallet`) hiển thị số dư, nạp ví tự động VNPay, nạp thủ công và sổ cái giao dịch
- **Hình 5.8:** Giao diện Hồ sơ cá nhân (`/profile`) và Hỗ trợ trực tiếp realtime với Admin (`/support`)
- **Hình 5.9:** Giao diện Trợ lý AI GameVault (nút nổi, khung hội thoại song ngữ, chip liên kết nguồn và nút Chat với Admin)
- **Hình 5.10:** Giao diện Dashboard Quản trị (`/admin`) với KPI 7/30 ngày, thống kê 4 trạng thái đơn hàng và Top 5 trò chơi bán chạy
- **Hình 5.11:** Giao diện Quản lý trò chơi (`/admin/games`) và quản lý gói cài đặt `.zip`
- **Hình 5.12:** Giao diện Quản trị Đơn hàng, Hoàn tiền (`/admin/refunds`), Nạp tiền (`/admin/wallet/topups`) và Hỗ trợ (`/admin/support`)

---

# DANH MỤC BẢNG BIỂU

- **Bảng 1.1:** Tổng hợp các công nghệ, thư viện và dịch vụ sử dụng trong dự án GameVault
- **Bảng 2.1:** Danh sách các tác nhân (Actors) của hệ thống GameVault
- **Bảng 2.2:** User Story US-01 — Mua / Nhận game và Tải gói cài đặt `.zip` trực tiếp trong Thư viện
- **Bảng 2.3:** User Story US-02 — Yêu cầu và Xử lý Hoàn tiền trong 48 giờ
- **Bảng 2.4:** User Story US-03 — Tư vấn và Tra cứu dữ liệu chính xác qua Trợ lý AI Hybrid RAG 2 giai đoạn
- **Bảng 2.5:** User Story US-04 — Phòng vệ bảo mật và Chống ảo giác trên Trợ lý AI (Guardrails)
- **Bảng 2.6:** Tổng hợp các yêu cầu phi chức năng trọng tâm của hệ thống GameVault
- **Bảng 2.7:** Cấu trúc bảng `AspNetUsers` (`ApplicationUser`)
- **Bảng 2.8:** Cấu trúc bảng `Categories`
- **Bảng 2.9:** Cấu trúc bảng `Games`
- **Bảng 2.10:** Cấu trúc bảng `Orders` và `OrderItems`
- **Bảng 2.11:** Cấu trúc bảng `Payments` và `UserLibraries`
- **Bảng 2.12:** Cấu trúc cụm Ví điện tử (`Wallets`, `WalletTopupRequests`, `VnPayTopups`, `WalletTransactions`, `WalletOperations`)
- **Bảng 2.13:** Cấu trúc bảng `RefundRequests`
- **Bảng 2.14:** Cấu trúc các bảng tương tác & kho tri thức AI (`GameReviews`, `UserWishlists`, `Notifications`, `SupportConversations`, `SupportMessages`, `PasswordResetOtps`, `AiKnowledgeChunks`)
- **Bảng 3.1:** Cấu hình môi trường phát triển cục bộ và thông số giới hạn AI
- **Bảng 3.2:** Kiến trúc đóng gói triển khai Production bằng Docker Compose và Caddy trên VPS Ubuntu (4 GB RAM)
- **Bảng 4.1:** Bộ 20 kịch bản kiểm thử (Test Case) tiêu biểu cho GameVault và Trợ lý AI Hybrid RAG
- **Bảng 4.2:** Tổng hợp kết quả kiểm thử tự động toàn hệ thống GameVault (1.198/1.198 PASS)
- **Bảng 4.3:** Kết quả thực nghiệm Ablation Study 4 cấu hình truy xuất RAG trên 30 truy vấn chuẩn (`Top-N = 5`, `CandidateTopK = 20`)
- **Bảng 4.4:** Kết quả đánh giá định lượng Hybrid RAG đa nhánh trên bộ benchmark 48 truy vấn thực tế (BM25 thuần vs. Hybrid RAG)

---

# BẢNG QUY ĐỔI CÁC TỪ VIẾT TẮT

| Từ viết tắt | Tiếng Anh đầy đủ | Nghĩa tiếng Việt |
|---|---|---|
| **AI** | Artificial Intelligence | Trí tuệ nhân tạo |
| **ANN** | Approximate Nearest Neighbors | Tìm kiếm láng giềng gần nhất xấp xỉ |
| **API** | Application Programming Interface | Giao diện lập trình ứng dụng |
| **BM25** | Best Matching 25 (Okapi BM25) | Thuật toán xếp hạng truy xuất thông tin theo từ khóa |
| **CI/CD** | Continuous Integration / Continuous Delivery | Tích hợp liên tục / Triển khai liên tục |
| **CORS** | Cross-Origin Resource Sharing | Cơ chế chia sẻ tài nguyên liên nguồn gốc |
| **CRUD** | Create, Read, Update, Delete | Các thao tác Tạo, Đọc, Cập nhật, Xóa dữ liệu |
| **DI** | Dependency Injection | Tiêm phụ thuộc |
| **DTO** | Data Transfer Object | Đối tượng truyền tải dữ liệu |
| **EF Core** | Entity Framework Core | Thư viện ánh xạ đối tượng – quan hệ cho .NET |
| **ERD** | Entity-Relationship Diagram | Lược đồ thực thể – mối kết hợp |
| **FOUC** | Flash of Unstyled Content | Hiện tượng nháy giao diện sai chủ đề khi tải trang |
| **HTTP / HTTPS** | Hypertext Transfer Protocol (Secure) | Giao thức truyền tải siêu văn bản (bảo mật) |
| **IDOR** | Insecure Direct Object Reference | Lỗ hổng tham chiếu đối tượng trực tiếp không an toàn |
| **IPN** | Instant Payment Notification | Thông báo kết quả thanh toán tức thời máy chủ–máy chủ |
| **JSON** | JavaScript Object Notation | Định dạng trao đổi dữ liệu dạng văn bản có cấu trúc |
| **JWT** | JSON Web Token | Chuẩn thẻ mã hóa xác thực không trạng thái |
| **KPI** | Key Performance Indicator | Chỉ số đo lường hiệu quả hoạt động |
| **LLM** | Large Language Model | Mô hình ngôn ngữ lớn |
| **MRR** | Mean Reciprocal Rank | Thứ hạng nghịch đảo trung bình |
| **nDCG** | Normalized Discounted Cumulative Gain | Độ lợi tích lũy chiết khấu chuẩn hóa theo thứ hạng |
| **NLP** | Natural Language Processing | Xử lý ngôn ngữ tự nhiên |
| **ORM** | Object-Relational Mapping | Ánh xạ đối tượng – quan hệ |
| **OTP** | One-Time Password | Mật khẩu xác thực dùng một lần |
| **PII** | Personally Identifiable Information | Thông tin định danh cá nhân nhạy cảm |
| **RAG** | Retrieval-Augmented Generation | Sinh văn bản tăng cường truy xuất tri thức |
| **RRF** | Reciprocal Rank Fusion | Hợp nhất thứ hạng nghịch đảo |
| **SPA** | Single-Page Application | Ứng dụng web đơn trang |
| **SQL** | Structured Query Language | Ngôn ngữ truy vấn có cấu trúc |
| **SSE** | Server-Sent Events | Truyền dữ liệu một chiều theo dòng từ máy chủ |
| **TTL** | Time To Live | Thời gian sống của dữ liệu trong bộ nhớ đệm |
| **UI / UX** | User Interface / User Experience | Giao diện người dùng / Trải nghiệm người dùng |
| **UML** | Unified Modeling Language | Ngôn ngữ mô hình hóa thống nhất |
| **UTC** | Coordinated Universal Time | Giờ phối hợp quốc tế |
| **VNPay** | Vietnam Payment | Cổng thanh toán trực tuyến VNPay |
| **VPS** | Virtual Private Server | Máy chủ riêng ảo triển khai ứng dụng |
| **XSS** | Cross-Site Scripting | Tấn công chèn mã kịch bản chéo trang |

---

# TÓM TẮT

Trong thị trường phân phối trò chơi số trực tuyến, người dùng không chỉ kỳ vọng quy trình mua sắm, thanh toán và tải gói cài đặt an toàn mà còn cần một trợ lý AI tư vấn trò chơi và giải đáp chính sách chính xác theo thời gian thực. Tuy nhiên, bộ lọc từ khóa cổ điển khó hiểu diễn đạt đồng nghĩa tự nhiên, trong khi gọi trực tiếp Mô hình Ngôn ngữ Lớn (LLM) dễ gây ảo giác thông tin, điểm mù tổng hợp (*Aggregation Blindspot*), trễ cập nhật dữ liệu và tốn hạn mức API.

Đề tài xây dựng hoàn chỉnh nền tảng phân phối trò chơi trực tuyến **GameVault** theo **Clean Architecture** trên **.NET 10 (ASP.NET Core Web API, EF Core 10, SignalR, Microsoft SQL Server)** và **Angular 21 (Standalone, Signals, Dark/Light Mode)**, sẵn sàng triển khai Production với **Docker Compose + Caddy HTTPS** và **GitHub Actions CI**. Hệ thống gồm 14 nhóm chức năng: xác thực JWT (*Remember Me* & *Email OTP*), hồ sơ, cửa hàng lọc giá sau giảm, Wishlist, thanh toán đa phương thức (VNPay Sandbox, Ví điện tử hỗ trợ **nạp tự động VNPay `WTP-`** song song **nạp thủ công** kèm sổ cái bất biến, Mô phỏng cục bộ, Miễn phí 0 ₫), hoàn tiền nguyên tử 48 giờ, tải gói `.zip` 3 tầng ngoài `wwwroot`, đánh giá 1–5 sao có kiểm duyệt, thông báo (gồm thông báo Admin thời gian thực), chat hỗ trợ SignalR và cổng quản trị `/admin` với Dashboard KPI loại trừ đơn hoàn tiền.

Trọng tâm nghiên cứu là **Trợ lý AI Hybrid RAG 6 trụ cột** song ngữ Anh–Việt: (1) Chunking theo cấu trúc `##` kết hợp đệ quy có chồng lấn ~15% và 13 trường Metadata tách biệt; (2) Embedding có quản lý phiên bản (`gemini-embedding-001` 512 chiều) chống trôi không gian vector; (3) Đồng bộ Vector Store thời gian thực trên SQL Server và RAM khi Admin CRUD trò chơi; (4) Định tuyến 0-LLM (hội thoại, hướng dẫn, SQL trực tiếp) kết hợp truy xuất 2 giai đoạn gồm **Metadata Filtering**, **Okapi BM25 ($k_1=1.5, b=0.75$) + Dense Cosine + RRF ($k=60$)** (`CandidateTopK = 20`) và **Stage-2 Reranking (`HybridRagReranker`)** có cắt tỉa nhiễu thích ứng; (5) Prompt Grounding XML + JSON Schema (`gemini-3.5-flash-lite`), phòng vệ Direct/Indirect Prompt Injection, cổng `HasConfidentMatch` và **Soft Extractive Fallback** khi nhà cung cấp `429`/`503`; (6) Kiểm thử và đánh giá định lượng tự động. Kết quả đạt **1.198/1.198 bài kiểm thử tự động PASS (100%)** (`205` Infrastructure + `671` WebApi + `322` Frontend). Trên bộ **Ablation 30 truy vấn chuẩn**, cấu hình đầy đủ nâng `Recall@5` lên **97,10%**, `Precision@5` lên **70,51%** (so với 30,00% khi chưa lọc & rerank), `MRR = 0,9493`, `nDCG@5 = 0,9534` và bảo mật **6/6 (100%)**; trên bộ **48 truy vấn đa nhánh**, `LocalHitRate = 70,83%`, `Recall@3` tăng từ **71,43%** lên **100,00%** và `MRR` tăng từ **0,6310** lên **0,9524**.

**Từ khóa:** GameVault, Phân phối trò chơi trực tuyến, Clean Architecture, Hybrid RAG, Okapi BM25, Reciprocal Rank Fusion (RRF), Reranking, Metadata Filtering, Google Gemini, ASP.NET Core 10, Angular 21, Docker Compose.
