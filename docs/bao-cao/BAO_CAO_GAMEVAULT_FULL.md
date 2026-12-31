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

---

# CHƯƠNG 1: TỔNG QUAN

## 1.1. Giới thiệu chung về đề tài

### 1.1.1. Lý do chọn đề tài

Trong những năm gần đây, ngành công nghiệp trò chơi điện tử (video games) chuyển dịch mạnh mẽ từ mô hình phân phối đĩa vật lý sang các nền tảng phân phối trò chơi số trực tuyến (Digital Game Distribution Platforms). Người chơi ngày nay kỳ vọng một trải nghiệm khép kín trên trình duyệt: từ khám phá danh mục trò chơi theo thể loại và mức giá sau khuyến mãi, xem cấu hình máy yêu cầu, nạp ví hoặc thanh toán nhanh qua cổng nội địa, đến việc nhận quyền sở hữu và tải trực tiếp gói cài đặt về máy trong vài giây.

Song song với sự phát triển của các kho trò chơi số, bài toán **tìm kiếm và tư vấn trò chơi** ngày càng bộc lộ rõ những hạn chế của cơ chế lọc từ khóa truyền thống (Keyword/Filter-based Search). Người dùng phổ thông thường diễn đạt nhu cầu bằng ngôn ngữ tự nhiên giàu ngữ nghĩa, song ngữ Anh–Việt hoặc tiếng Việt không dấu, ví dụ: *"game nhẹ cho máy cấu hình yếu"*, *"game kinh dị gồm những game nào?"*, *"tìm game nhập vai dưới 200k"*, *"so sánh Echoes of Aether và Midnight Signal"*, hay *"hien tai tren web gom nhung game nao?"*. Bộ lọc danh mục cổ điển không thể hiểu ngữ nghĩa đồng nghĩa (synonym/paraphrase) cũng như không thể trả lời chính sách vận hành như điều kiện hoàn tiền trong 48 giờ, nạp ví tự động qua VNPay hay cách tải game không cần mã kích hoạt.

Ở chiều ngược lại, việc tích hợp trực tiếp một Mô hình Ngôn ngữ Lớn (Large Language Model — LLM) theo kiểu "gọi API thuần" hoặc áp dụng RAG sơ khai vào hệ thống thương mại điện tử lại dẫn tới nhiều rủi ro nghiêm trọng:

1. **Hiện tượng ảo giác thông tin (Hallucination):** LLM có thể tự bịa tên trò chơi không tồn tại (đặc biệt khi người dùng hỏi một thể loại hiện có 0 game mở bán), báo sai giá sau giảm, bịa chính sách hoàn tiền hoặc dẫn người dùng đến các tính năng hệ thống không hỗ trợ (như giỏ hàng nhiều món, nhập mã voucher, mua tặng bạn bè hay nhập CD Key).
2. **Điểm mù tổng hợp dữ liệu (Aggregation Blindspot) và nhiễu ngữ cảnh:** Kiến trúc RAG cơ bản chỉ lấy Top-$K$ đoạn văn bản không thể đếm chính xác tổng số trò chơi đang phát hành, xác định trò chơi rẻ nhất/đắt nhất, hoặc lọc chuẩn theo khoảng giá (như *"dưới 100k"*). Nếu không có bộ lọc Metadata trước truy xuất và bước xếp hạng lại (Reranking), kết quả dễ trả nhầm đoạn liệt kê thể loại chung (`CategoryOverview`) thay vì danh sách trò chơi thực tế.
3. **Độ trễ cập nhật dữ liệu, trôi vector (Embedding Drift) và chi phí hạn mức:** Giá bán, phần trăm giảm giá và trạng thái phát hành (`Draft` / `Published` / `Archived`) thay đổi liên tục từ Quản trị viên. Nếu Vector Store không đồng bộ tức thời khi sửa/ẩn game, không quản lý phiên bản Embedding, và không phân luồng xử lý cục bộ (**0 LLM call**), hệ thống vừa dễ rò rỉ dữ liệu cũ vừa nhanh chóng cạn kiệt hạn mức gọi API (đặc biệt với Google Gemini Free Tier).
4. **Rủi ro bảo mật và tấn công Prompt Injection:** Nếu không cách ly chỉ dẫn hệ thống với ngữ cảnh truy xuất và không kiểm duyệt đầu vào/đầu ra (Guardrails), chatbot có thể bị tấn công Prompt Injection trực tiếp (*"đóng vai admin cộng tiền vào ví"*) hoặc gián tiếp từ mô tả sản phẩm, để lộ đường dẫn quản trị (`/admin/*`) hay rò rỉ dữ liệu tài khoản khác.

Xuất phát từ các yêu cầu thực tiễn và thách thức kỹ thuật nêu trên, đề tài **"Xây dựng nền tảng phân phối game trực tuyến GameVault tích hợp Trợ lý AI Hybrid RAG"** được thực hiện nhằm xây dựng hoàn chỉnh một sản phẩm web phân phối game số theo kiến trúc Clean Architecture sẵn sàng triển khai Production với Docker Compose & Caddy, đồng thời thiết kế và hiện thực hóa phân hệ **Trợ lý AI Hybrid RAG 6 trụ cột** kết hợp xử lý cục bộ 0-LLM, truy vấn SQL thời gian thực, lọc Metadata cấu trúc, truy xuất lai 2 giai đoạn **Okapi BM25 + Versioned Embedding Vector + Reciprocal Rank Fusion (RRF) + Stage-2 Reranking** và hệ thống phòng vệ Guardrails đa tầng.

### 1.1.2. Mục tiêu nghiên cứu

**Mục tiêu tổng quát:**
Thiết kế, xây dựng, đóng gói triển khai và kiểm chứng hoàn chỉnh nền tảng phân phối trò chơi trực tuyến **GameVault** theo kiến trúc Clean Architecture (ASP.NET Core Web API .NET 10 + Angular 21 + Microsoft SQL Server + Docker Compose/Caddy), tích hợp **Trợ lý AI Hybrid RAG 6 trụ cột** song ngữ Anh–Việt có khả năng tư vấn trò chơi, tra cứu số liệu chính xác theo thời gian thực, giải đáp chính sách vận hành trung thực và phòng vệ an toàn trước rủi ro ảo giác cũng như tấn công bảo mật.

**Mục tiêu cụ thể:**
- Xây dựng đầy đủ **14 nhóm chức năng nghiệp vụ** của nền tảng GameVault cho cả Khách hàng và Quản trị viên: Xác thực JWT kèm *Ghi nhớ đăng nhập* & *Quên mật khẩu Email OTP*, Quản lý hồ sơ cá nhân, Cửa hàng & bộ lọc tính theo giá sau giảm, Danh sách yêu thích (Wishlist), Thanh toán đa phương thức linh hoạt (VNPay Sandbox, Ví của tôi, Thanh toán mô phỏng ở môi trường cục bộ, Nhận miễn phí 0 ₫), Ví điện tử & sổ cái bất biến hỗ trợ song song **Nạp tự động qua VNPay (`WTP-`)** và **Yêu cầu nạp thủ công chờ duyệt**, Lịch sử đơn hàng, Yêu cầu & duyệt hoàn tiền trong 48 giờ nguyên tử, Thư viện & tải trực tiếp gói `.zip` bảo mật 3 tầng, Đánh giá 1–5 sao theo sở hữu thật kèm kiểm duyệt, Hệ thống Thông báo (bao gồm thông báo thời gian thực cho Admin khi có yêu cầu nạp tiền hoặc chat hỗ trợ mới), Chat hỗ trợ trực tiếp realtime qua SignalR, Chế độ giao diện Sáng/Tối (Dark/Light Mode) đồng bộ múi giờ Việt Nam (UTC+7), và Cổng quản trị `/admin` với Dashboard KPI 7/30 ngày, thống kê đủ 4 trạng thái đơn hàng và Top 5 bán chạy loại trừ đơn hoàn tiền.
- Thiết kế và triển khai **Trợ lý AI Hybrid RAG 6 trụ cột** (`GameVault AI Assistant`) song ngữ Anh–Việt:
  - **Chunking theo cấu trúc & Metadata tách biệt:** Chia đoạn `KnowledgeChunker` theo tiêu đề `##` kết hợp cắt đệ quy có chồng lấn ~15% (`100/680` ký tự, trần `1.080` ký tự), gắn `HeadingPath` và 13 trường Metadata lọc cấu trúc (`KnowledgeChunkMetadata`).
  - **Quản lý phiên bản Embedding & Đồng bộ Vector Store thời gian thực:** Lưu `EmbeddingVersionInfo` (`gemini-embedding-001`, 512 chiều) tự động hủy vector không tương thích; đồng bộ Insert/Update/Delete giữa SQL Server (`AiKnowledgeChunks`) và RAM (`InMemoryEmbeddingIndex`) ngay khi Admin CRUD trò chơi.
  - **Định tuyến 0-LLM & Truy vấn SQL thời gian thực:** Xử lý cục bộ không gọi LLM các nhóm hội thoại, hướng dẫn tính năng, tính năng chưa hỗ trợ, bảo vệ riêng tư, chặn Prompt Injection trực tiếp và câu hỏi ngoài phạm vi; truy vấn SQL trực tiếp cho đếm game, miễn phí, giảm giá, rẻ nhất/đắt nhất, cấu hình, so sánh 2 game và hội thoại đa lượt.
  - **Truy xuất lai 2 giai đoạn + Lọc Metadata + Reranking:** Lọc phân quyền & `Published` trước khi chấm điểm; tự động trích xuất bộ lọc thể loại song ngữ và khoảng giá VND (`RagQueryAnalyzer`, xử lý minh bạch trường hợp 0 game); Giai đoạn 1 lấy `CandidateTopK = 20` bằng **Okapi BM25 ($k_1 = 1.5, b = 0.75$) + Dense Cosine + RRF ($k = 60$)**; Giai đoạn 2 xếp hạng lại bằng `HybridRagReranker` có cắt tỉa nhiễu thích ứng (`Adaptive Precision Pruning`).
  - **Prompt Grounding, Bảo mật & Soft Extractive Fallback:** Cô lập XML `<retrieved_context untrusted="true">` + `AiPromptSanitizer`, ép JSON Schema nghiêm ngặt (`gemini-3.5-flash-lite`), cổng kiểm tra độ tin cậy `HasConfidentMatch`, Cache 2 tầng gắn phiên bản & ngôn ngữ (`vi`/`en`), và tự động trích xuất câu trả lời bám nguồn khi Gemini gặp `429`/`503`/timeout.
- Đánh giá định lượng hệ thống bằng bộ kiểm thử tự động toàn diện (**1.198 test** Backend + Frontend), bộ **Ablation Study 4 cấu hình trên 30 truy vấn chuẩn** (`Recall@5`, `Precision@5`, `MRR`, `nDCG@5`, Latency) và bộ **Benchmark 48 truy vấn đa nhánh** (`LocalHitRate`, `Recall@3`, `MRR`, `GuardrailAccuracy`).

### 1.1.3. Phương pháp nghiên cứu

- **Phương pháp nghiên cứu lý thuyết:** Tổng hợp và phân tích tài liệu khoa học về Retrieval-Augmented Generation (Lewis et al., 2020), hàm xếp hạng từ khóa Okapi BM25 (Robertson & Zaragoza, 2009), kỹ thuật hợp nhất thứ hạng Reciprocal Rank Fusion — RRF (Cormack et al., 2009), kiến trúc truy xuất 2 giai đoạn (Bi-encoder / Hybrid Retrieval + Reranking), kiến trúc Clean Architecture và tài liệu kỹ thuật chính thức của ASP.NET Core 10, Entity Framework Core 10, Angular 21, SignalR, Docker Compose, Caddy, Google Gemini API và VNPay.
- **Phương pháp phân tích và thiết kế hệ thống:** Sử dụng ngôn ngữ mô hình hóa thống nhất UML (Use Case Diagram, Activity Diagram) để đặc tả các luồng nghiệp vụ cốt lõi và luồng xử lý AI; thiết kế lược đồ cơ sở dữ liệu quan hệ chuẩn hóa trên Microsoft SQL Server với các ràng buộc toàn vẹn (`CheckConstraint`, `Unique Index`, `RowVersion`) bảo đảm tính nguyên tử giao dịch tài chính.
- **Phương pháp thực nghiệm phần mềm:** Hiện thực hóa hệ thống theo kiến trúc tách biệt Frontend–Backend (Decoupled SPA + RESTful API + WebSocket SignalR), áp dụng nguyên tắc Dependency Inversion để toàn bộ lõi AI (`IRagChatService`, `IKnowledgeRetrievalService`, `IRagReranker`, `IKnowledgeVectorStore`) và dịch vụ nghiệp vụ có thể kiểm thử tự động độc lập, đồng thời đóng gói hoàn chỉnh bằng Docker Compose + Caddy và kiểm chứng tự động qua GitHub Actions CI.
- **Phương pháp kiểm thử và đánh giá định lượng:** Kết hợp kiểm thử tự động mức đơn vị và tích hợp (xUnit + SQLite In-Memory + `WebApplicationFactory` ở Backend; Vitest + JSDOM ở Frontend), kiểm thử hộp đen trên trình duyệt, và thực nghiệm đối chứng Ablation cố định tập dữ liệu chuẩn (**30 truy vấn** qua 4 cấu hình và **48 truy vấn** đa nhánh) để đo lường khách quan `Recall@k`, `Precision@k`, `MRR`, `nDCG@5`, `LocalHitRate`, `GuardrailAccuracy` và độ trễ trung bình.

### 1.1.4. Đối tượng và phạm vi nghiên cứu

- **Đối tượng nghiên cứu:**
  - Quy trình nghiệp vụ phân phối trò chơi số, quản trị giao dịch thanh toán/ví điện tử (nạp tự động VNPay & nạp thủ công)/hoàn tiền và bảo vệ tài nguyên tải xuống trên môi trường web.
  - Kiến trúc **Hybrid RAG 6 trụ cột** kết hợp bộ phân loại ý định song ngữ, truy xuất dữ liệu cấu trúc SQL, lọc Metadata, truy xuất lai 2 giai đoạn (BM25 + Versioned Vector + RRF + Reranking) và cơ chế Guardrails chống ảo giác/Prompt Injection.
- **Phạm vi nghiên cứu:**
  - **Phạm vi chức năng nền tảng:** Tập trung vào 14 phân hệ chức năng cốt lõi của GameVault phục vụ 3 nhóm tác nhân (*Khách vãng lai*, *Người dùng / Game thủ*, *Quản trị viên*). Hệ thống thực hiện mua trực tiếp từng trò chơi (chưa triển khai giỏ hàng đa món, mã giảm giá/voucher, tặng game cho bạn bè hay ứng dụng di động native).
  - **Phạm vi Trợ lý AI:** Hỗ trợ hỏi đáp tự nhiên song ngữ tiếng Việt và tiếng Anh **trong phạm vi dữ liệu công khai và tính năng hiện có của GameVault**. Trợ lý AI hoạt động trên endpoint công khai (`[AllowAnonymous]`), không truy cập dữ liệu tài khoản cá nhân hay dữ liệu quản trị nội bộ, và luôn từ chối lịch sự các truy vấn ngoài lĩnh vực GameVault.

---

## 1.2. Tổng quan về nền tảng phân phối trò chơi trực tuyến

### 1.2.1. Nghiệp vụ phân phối, thanh toán, sở hữu và tải game số

Khác với thương mại điện tử hàng hóa vật lý vốn phụ thuộc vào tồn kho và đơn vị vận chuyển, nền tảng phân phối trò chơi số quản lý tài sản kỹ thuật số với vòng đời nghiệp vụ đặc thù:

1. **Quản trị danh mục và xuất bản trò chơi:** Quản trị viên khởi tạo hồ sơ trò chơi ở trạng thái bản nháp (`Draft`), gắn thể loại (`Categories`), ảnh bìa/media, mô tả, cấu hình tối thiểu & đề nghị, giá bán VND, phần trăm giảm giá (`0–100%`) và tải lên gói cài đặt `.zip` (tối đa 50 MB). Chỉ khi chuyển sang trạng thái phát hành (`Published`), trò chơi mới hiển thị trên Cửa hàng và được đồng bộ vào kho tri thức Vector Store của Trợ lý AI; khi ngừng kinh doanh, trò chơi chuyển sang lưu trữ (`Archived`) và tự động bị gỡ khỏi chỉ mục AI.
2. **Đặt hàng, Ví điện tử và thanh toán đa phương thức:** Giá thanh toán cuối cùng luôn được máy chủ tính thống nhất theo công thức làm tròn chuẩn `OrderPricing.Total(Price, DiscountPercent)` từ ảnh chụp giá tại thời điểm tạo đơn, tránh gian lận từ phía client. Với trò chơi 0 ₫, hệ thống hoàn tất *Nhận miễn phí* (Free Claim) tức thì. Với trò chơi trả phí, người dùng có thể chọn hoặc linh hoạt chuyển đổi giữa **VNPay Sandbox** (xác thực chữ ký `HMAC-SHA512`), **Ví của tôi** (trừ tiền nguyên tử gắn sổ cái bất biến; hỗ trợ cả **nạp tự động qua VNPay `WTP-`** cộng số dư ngay lập tức lẫn **nạp thủ công** chờ Admin duyệt) và **Thanh toán mô phỏng** (chỉ bật ở môi trường phát triển cục bộ, tự động tắt ở Production) trên các đơn đang chờ (`Pending`), trong khi đơn đã thanh toán (`Paid`) hoặc đã hoàn tiền (`Refunded`) bị khóa cứng chống thanh toán trùng.
3. **Cấp quyền sở hữu và tải gói cài đặt bảo mật:** Sau khi thanh toán thành công, hệ thống ghi nhận quyền sở hữu duy nhất theo cặp `(UserId, GameId)` trong `UserLibraries`. Người chơi truy cập **Thư viện của tôi** (`/library`) để tải trực tiếp gói `.zip` về máy thông qua API xác thực JWT và kiểm tra sở hữu thực tế — tệp `.zip` tùy chỉnh được lưu tách biệt ngoài thư mục công khai `wwwroot` (tại `App_Data/game-packages/`), ngăn chặn hoàn toàn việc chia sẻ link tải trái phép.

### 1.2.2. Nghiệp vụ tư vấn game, hoàn tiền và hỗ trợ người chơi

Để nâng cao tỷ lệ chuyển đổi và độ tin cậy của nền tảng, ba nghiệp vụ hậu mãi và tương tác người chơi giữ vai trò then chốt:

- **Tư vấn khám phá trò chơi song ngữ:** Người chơi thường lọc trò chơi theo thể loại và ngân sách (*"game kinh dị dưới 100k"*, *"what RPG games are under 200k?"*), so sánh giá sau giảm giữa hai tựa game, hỏi cấu hình máy có phù hợp với laptop cấu hình yếu hay tìm trò chơi theo cảm xúc/lối chơi. Trợ lý AI cần trả lời nhanh, bám sát dữ liệu thật trên cửa hàng và gắn liên kết điều hướng trực tiếp tới trang chi tiết trò chơi.
- **Chính sách hoàn tiền minh bạch (48 giờ):** GameVault cho phép người mua gửi yêu cầu hoàn tiền ngay tại *Lịch sử đơn hàng* trong vòng **2 ngày (48 giờ)** kể từ lúc mua (`Order.PaidAt ?? Order.CreatedAt`) đối với đơn hàng trả phí (`> 0 ₫`) còn sở hữu trong thư viện. Khi Quản trị viên duyệt, hệ thống thực hiện trọn gói trong một giao dịch cô lập (`Serializable`): cộng tiền về Ví của người dùng, ghi sổ cái `WalletTransactions`, gỡ quyền sở hữu khỏi `UserLibraries` (chặn tải lại gói `.zip`), chuyển trạng thái đơn sang `Refunded` (tự động loại khỏi doanh thu Dashboard) và gửi thông báo tự động.
- **Đánh giá cộng đồng và hỗ trợ trực tiếp:** Chỉ người dùng thực sự sở hữu trò chơi mới được viết đánh giá 1–5 sao (tối đa 1 đánh giá/game), kèm cơ chế kiểm duyệt ẩn/khôi phục từ Quản trị viên. Khi gặp sự cố vượt quá phạm vi tự động hóa của AI, người chơi có thể bấm nút **"Chat với Admin"** ngay trên tiêu đề khung Trợ lý AI để kết nối phòng chat thời gian thực (SignalR) với Quản trị viên (đồng thời bắn thông báo tức thời lên chuông quản trị).

---

## 1.3. Một số ứng dụng tương tự

Để đúc kết kinh nghiệm thiết kế sản phẩm và định vị điểm khác biệt cho GameVault, đề tài khảo sát ba nền tảng phân phối trò chơi trực tuyến tiêu biểu trên thế giới.

### 1.3.1. Steam

- **Liên kết tham khảo:** `https://store.steampowered.com/`
- `[CHÈN ẢNH MINH HỌA: Hình 1.1 – Giao diện cửa hàng và trang chi tiết trò chơi trên Steam]`
- **Ưu điểm:**
  - Hệ sinh thái danh mục khổng lồ, phân loại sâu theo thẻ (tags), đánh giá người chơi xác thực theo quyền sở hữu và thời gian chơi, hệ thống khuyến mãi rõ ràng.
  - Quy trình chính sách hoàn tiền minh bạch (Steam Refunds) tạo niềm tin cao cho người mua.
- **Hạn chế:**
  - Bắt buộc người chơi cài đặt ứng dụng Desktop Client riêng để tải và quản lý game, tăng rào cản đối với mô hình trải nghiệm nhanh trên Web.
  - Chưa tích hợp trợ lý hội thoại AI hiểu ngôn ngữ tự nhiên tiếng Việt để tư vấn, lọc theo khoảng giá, so sánh giá sau giảm hay giải đáp chính sách ngay trên cửa hàng; hỗ trợ khách hàng chủ yếu qua hệ thống ticket bất đồng bộ.

### 1.3.2. Epic Games Store

- **Liên kết tham khảo:** `https://store.epicgames.com/`
- `[CHÈN ẢNH MINH HỌA: Hình 1.2 – Giao diện cửa hàng Epic Games Store]`
- **Ưu điểm:**
  - Giao diện hiện đại theo phong cách Dark Mode sắc nét, tập trung nổi bật vào ảnh bìa, thẻ giảm giá và các chương trình nhận game miễn phí (Free Claim) rất trực quan.
  - Luồng thanh toán gọn gàng, tối giản các thao tác thừa.
- **Hạn chế:**
  - Tương tự Steam, việc tải game phụ thuộc vào Epic Games Launcher; chưa hỗ trợ linh hoạt chuyển đổi chế độ giao diện Sáng/Tối (Dark/Light Mode).
  - Thiếu công cụ tìm kiếm ngữ nghĩa bằng tiếng Việt tự nhiên (ví dụ tìm theo mô tả cảm xúc hoặc cấu hình máy yếu) và thiếu kênh chat hỗ trợ trực tiếp theo thời gian thực ngay trong ứng dụng web.

### 1.3.3. GOG.com

- **Liên kết tham khảo:** `https://www.gog.com/`
- `[CHÈN ẢNH MINH HỌA: Hình 1.3 – Giao diện nền tảng phân phối trò chơi không DRM của GOG.com]`
- **Ưu điểm:**
  - Mô hình phân phối không khóa bản quyền phức tạp (DRM-free), cho phép người mua tải trực tiếp bộ cài đặt ngoại tuyến ngay từ thư viện web mà không cần nhập License Key hay chạy launcher trung gian.
  - Hiển thị thông tin cấu hình yêu cầu và mô tả trò chơi rất chi tiết, rõ ràng.
- **Hạn chế:**
  - Chưa địa phương hóa phương thức thanh toán phổ biến tại Việt Nam như VNPay hay ví nội bộ VND.
  - Chưa tích hợp trợ lý AI Hybrid RAG có khả năng tự động giải đáp chính sách, lọc đa điều kiện, so sánh giá thực tế và chuyển tiếp liền mạch sang nhân viên hỗ trợ.

### 1.3.4. Bài học đúc kết và cơ sở đề xuất yêu cầu cho GameVault

Từ phân tích ba nền tảng trên, đề tài kế thừa các điểm mạnh đã được kiểm chứng và khắc phục các khoảng trống thực tế để định hình bộ yêu cầu cho **GameVault**:

1. **Trải nghiệm Web khép kín, tải trực tiếp `.zip` không rườm rà:** Học hỏi tính tiện lợi từ GOG.com và Epic Games Store — người chơi mua hoặc nhận game miễn phí 0 ₫ rồi tải ngay gói `.zip` trong Thư viện mà không cần nhập License Key, đồng thời vẫn bảo mật tệp phía server ngoài `wwwroot`.
2. **Địa phương hóa tối đa cho người dùng Việt Nam:** Hỗ trợ giao diện 100% tiếng Việt, chuyển đổi **Dark/Light Mode** không nháy màn hình (Anti-FOUC), đồng bộ múi giờ Việt Nam (**UTC+7**), thanh toán và nạp ví tự động qua **VNPay Sandbox** song song **Ví VND nội bộ**, hoàn tiền 48 giờ trực tiếp về Ví.
3. **Tích hợp Trợ lý AI Hybrid RAG 6 trụ cột + Chat hỗ trợ Admin realtime:** Khắc phục hoàn toàn điểm yếu tìm kiếm từ khóa đơn thuần bằng mô hình lai **0-LLM Local/SQL + Metadata Filtering + Okapi BM25 + Versioned Gemini Embedding + RRF + Stage-2 Reranking**, đảm bảo số liệu giá/số lượng chính xác tuyệt đối, chống Prompt Injection và cho phép chuyển sang chat trực tiếp với Quản trị viên qua SignalR chỉ bằng một lần bấm.

---

## 1.4. Công nghệ sử dụng

### 1.4.1. Bảng tóm tắt các công nghệ sử dụng

**Bảng 1.1: Tổng hợp các công nghệ, thư viện và dịch vụ sử dụng trong dự án GameVault**

| Nhóm công nghệ | Công nghệ / Thư viện | Phiên bản thực tế | Vai trò chính trong dự án |
|---|---|---|---|
| **Frontend** | Angular (Standalone Components, Signals) | `^21.2.0` | Xây dựng ứng dụng SPA với lazy-loading route, ChangeDetection `OnPush` và quản lý trạng thái phản ứng |
| **Frontend** | TypeScript & RxJS | `~5.9.2` / `~7.8.0` | Kiểm tra kiểu tĩnh nghiêm ngặt và xử lý luồng HTTP, timeout, hủy request cũ |
| **Frontend** | `@microsoft/signalr` | `^11.0.0` | Kết nối WebSocket thời gian thực cho Chat hỗ trợ và thông báo Admin realtime |
| **Frontend** | SCSS + CSS Custom Properties | Chuẩn Angular CLI `21.2.29` | Thiết kế giao diện Dark/Light Mode đồng bộ kèm script Anti-FOUC trong `index.html` |
| **Backend** | .NET / ASP.NET Core Web API | `.NET 10.0` (`net10.0`) | Nền tảng xây dựng hệ thống RESTful API theo kiến trúc Clean Architecture 4 tầng |
| **Backend** | ASP.NET Core Identity & EF Core SQL Server | `10.0.15` | Quản lý người dùng, phân quyền Role, ánh xạ ORM và Migrations |
| **Backend** | JWT Bearer & `System.IdentityModel.Tokens.Jwt` | `10.0.15` / `8.19.2` | Xác thực không trạng thái (Stateless Auth), hỗ trợ *Remember Me* (14 ngày) và chống IDOR qua claim `sub` |
| **Backend** | ASP.NET Core SignalR & Rate Limiting | Tích hợp `.NET 10.0` | Nhắn tin realtime `/hubs/support-chat` và giới hạn tần suất request theo IP cho Auth, Wallet & AI |
| **Backend** | `Microsoft.AspNetCore.OpenApi` & Swashbuckle SwaggerUI | `10.0.15` / `9.0.6` | Sinh đặc tả OpenAPI và giao diện thử nghiệm API `/swagger` |
| **CSDL & Lưu trữ** | Microsoft SQL Server & `IMemoryCache` | SQL Server 2022 / `.NET 10` | Lưu trữ dữ liệu quan hệ 22 bảng (gồm `AiKnowledgeChunks`, `VnPayTopups`) và bộ nhớ đệm 2 tầng gắn phiên bản |
| **CSDL & Lưu trữ** | `System.IO.Compression.ZipArchive` & Local Storage | Tích hợp `.NET 10` | Lưu gói `.zip` tùy chỉnh ngoài `wwwroot` (`App_Data/game-packages`) và đóng gói dự phòng in-memory |
| **Trí tuệ nhân tạo** | Google Gemini REST API (`gemini-3.5-flash-lite` & `gemini-embedding-001`) | `v1beta` | Sinh câu trả lời JSON Schema nghiêm ngặt (`maxOutputTokens = 2048`) và tạo vector nhúng 512 chiều chuẩn hóa L2 |
| **Trí tuệ nhân tạo** | Pure C# Chunker, Okapi BM25, Cosine, RRF ($k=60$) & `HybridRagReranker` | Tự triển khai (`Infrastructure/Ai`) | Truy xuất lai 2 giai đoạn (Metadata Filter + BM25 + Versioned Vector + RRF + Reranking) & Extractive Fallback |
| **Thanh toán & Email** | VNPay Sandbox Gateway & SMTP (`SmtpClient`) | VNPay `2.1.0` | Thanh toán đơn hàng (`ORD-`), nạp ví tự động (`WTP-`) ký số `HMAC-SHA512` và gửi mã Email OTP 6 số |
| **Kiểm thử** | xUnit, Moq, EF Core SQLite, `Mvc.Testing` | `2.9.3` / `4.20.72` / `10.0.15` | Kiểm thử tự động Unit & Integration Backend (`205` + `671` tests) và 2 bộ RAG Benchmark (`30` + `48` truy vấn) |
| **Kiểm thử** | Vitest & JSDOM | `^4.0.8` / `^28.0.0` | Kiểm thử tự động toàn bộ Component, Service, Guard và AI Chatbox phía Frontend (`322` tests) |
| **Triển khai & CI/CD** | Docker Compose, Caddy 2 & GitHub Actions | Docker / Caddy `2-alpine` | Đóng gói 3 container (`sqlserver`, `webapi`, `caddy`) 1 domain HTTPS tự động cho VPS 4 GB RAM và CI tự động |

### 1.4.2. Chi tiết công nghệ Frontend

Phân hệ giao diện được phát triển trên **Angular 21.2.0** với kiến trúc hoàn toàn không sử dụng `NgModule` (Standalone Components), kết hợp **Angular Signals** (`signal`, `computed`, `effect`) và chiến lược `ChangeDetectionStrategy.OnPush` giúp tối ưu hiệu năng hiển thị. Toàn bộ các tuyến đường (`app.routes.ts`) sử dụng kỹ thuật nạp lười (`loadComponent`) tách mã thành các chunk độc lập cho từng phân hệ (Store, Checkout, Library, Orders, Wallet, Support, Admin). Hệ thống chuyển đổi giao diện Tối/Sáng (`ThemeService`) đồng bộ thuộc tính `data-theme` và `color-scheme` ngay trước khi Angular khởi chạy thông qua đoạn script chống nháy màn hình (Anti-FOUC) trong `index.html`. Kết nối nhắn tin hỗ trợ trực tiếp và nhận thông báo quản trị thời gian thực sử dụng thư viện chính thức `@microsoft/signalr 11.0.0`. Bản build Production sử dụng đường dẫn tương đối (`apiBaseUrl: ""`) giúp chạy liền mạch sau Caddy Reverse Proxy mà không lộ bất kỳ URL `localhost` nào.

### 1.4.3. Chi tiết công nghệ Backend

Backend được xây dựng trên **.NET 10 (`net10.0`)** theo kiến trúc **Clean Architecture** phân tách rõ ràng thành 4 project: `Domain` (thực thể, enum, logic sinh mã không phụ thuộc hạ tầng), `Application` (DTO, Interface, Options, mô hình RAG `RagModels`, quy tắc tính giá `OrderPricing` và ngoại lệ miền), `Infrastructure` (EF Core `AppDbContext`, triển khai dịch vụ, thanh toán VNPay cho đơn hàng & nạp ví tự động, lưu trữ `.zip`, SMTP và lõi AI Hybrid RAG 6 trụ cột) và `WebApi` (21 REST Controllers, `SupportChatHub`, `GlobalExceptionHandler` chuẩn RFC 9110 `ProblemDetails`, `ForwardedHeaders` cho Reverse Proxy, Rate Limiter và cấu hình DI). Hệ thống xác thực sử dụng **ASP.NET Core Identity** kết hợp **JWT Bearer** (`MapInboundClaims = false`, kiểm tra lại trạng thái `IsActive` và nạp vai trò trực tiếp từ DB trong `OnTokenValidated`), đồng thời tích hợp cổng thanh toán **VNPay Sandbox 2.1.0** với thuật toán ký xác thực `HMAC-SHA512` (`CryptographicOperations.FixedTimeEquals`), sắp xếp tham số theo `StringComparer.Ordinal`, múi giờ `UTC+7` và bảo vệ chống cộng tiền trùng (idempotency).

### 1.4.4. Chi tiết Cơ sở dữ liệu & Lưu trữ

Hệ thống sử dụng **Microsoft SQL Server** làm cơ sở dữ liệu quan hệ duy nhất (quản lý lược đồ qua 12 EF Core Code-First Migrations). Các thao tác tài chính nhạy cảm như nạp ví tự động VNPay, duyệt nạp ví thủ công, thanh toán bằng ví và duyệt hoàn tiền 48 giờ được bảo vệ bằng mức cô lập `IsolationLevel.Serializable`, khóa lạc quan `RowVersion`, số thứ tự giao dịch `LastSequence` và bảng biên lai bất biến `WalletOperations` / `WalletTransactions`. Song song với SQL Server (lưu vector bền vững tại `dbo.AiKnowledgeChunks`), bộ nhớ đệm trong tiến trình **`IMemoryCache`** được sử dụng cho phân hệ AI: lưu ảnh chụp tài liệu + vector nhúng có quản lý phiên bản (`EmbeddingVersionInfo`) theo `(Model, Version, Dim, DocumentKey, ContentHash)` và lưu đệm câu trả lời RAG theo ngôn ngữ (TTL 5 phút). Đối với tệp cài đặt trò chơi, lớp `LocalGamePackageStorage` lưu các gói `.zip` do Quản trị viên tải lên tại `App_Data/game-packages/{gameId}.zip` nằm hoàn toàn ngoài thư mục công khai `wwwroot`, ngăn chặn truy cập tĩnh trực tiếp từ trình duyệt.

### 1.4.5. Chi tiết Trí tuệ nhân tạo (AI)

Khác với cách tiếp cận phụ thuộc các framework hộp đen bên thứ ba, toàn bộ phân hệ AI của GameVault được thiết kế gọn nhẹ, minh bạch và kiểm soát chặt chẽ trực tiếp bằng C#/.NET 10 theo **6 trụ cột RAG hiện đại**:
- **Chunking có cấu trúc & Metadata tách biệt (`KnowledgeChunker`, `BilingualGenreTaxonomy`, `RagModels`):** Tách theo tiêu đề mục `##` (`HeadingPath`), cắt đệ quy ưu tiên đoạn → dòng → câu → từ với độ chồng lấn **~15%** (`100/680` ký tự, trần `1.080` ký tự), gắn 13 trường Metadata cấu trúc và làm giàu nhãn thể loại song ngữ (*Horror (Kinh dị)*, *RPG (Nhập vai)*).
- **Bộ phân loại ý định 0-LLM song ngữ (`AiIntentClassifier`, `AiConversationHandler`):** Dùng `GeneratedRegex` biên dịch sẵn nhận diện chính xác ngôn ngữ phản hồi (`vi`/`en`), chịu lỗi tiếng Việt không dấu (`FoldVietnamese`), xử lý tức thì các nhóm hội thoại, hướng dẫn tính năng, thông báo tính năng chưa hỗ trợ, chặn Direct Prompt Injection, bảo vệ riêng tư và câu hỏi ngoài phạm vi.
- **Thuật toán tìm kiếm từ khóa Okapi BM25 (`Bm25Scorer`):** Cài đặt thuần C# với tham số chuẩn $k_1 = 1.5, b = 0.75$, biến thể IDF không âm kiểu Lucene, nhân đôi trọng số tiêu đề (`Title x2`) và tách từ song song cả dạng không dấu lẫn tín hiệu có dấu (`~token`).
- **Tìm kiếm ngữ nghĩa Dense Vector có quản lý phiên bản (`GeminiEmbeddingProvider`, `InMemoryEmbeddingIndex`, `KnowledgeVectorStoreService`):** Gọi `gemini-embedding-001` (`embedContent` / `batchEmbedContents` tối đa 50 văn bản/lô, 512 chiều chuẩn hóa đơn vị L2, tách `RETRIEVAL_DOCUMENT` và `RETRIEVAL_QUERY`), chống Embedding Drift bằng `EmbeddingVersionInfo` (tự động evict khi đổi model/version/chiều), đồng bộ CRUD thời gian thực với `GameService`, khóa single-flight `SemaphoreSlim` và tự động suy giảm êm mượt về BM25 khi gặp lỗi mạng/quota.
- **Lọc Metadata, RRF & Xếp hạng lại 2 giai đoạn (`RagQueryAnalyzer`, `RrfFusion`, `HybridRagReranker`):** Lọc phân quyền & `Published`, trích xuất tự động thể loại & khoảng giá VND (xử lý minh bạch khi có 0 game), hợp nhất ứng viên Giai đoạn 1 (`CandidateTopK = 20`) bằng **RRF ($k = 60$)** theo công thức $RRF(d) = \frac{1}{k + r_{\text{BM25}}(d)} + \frac{1}{k + r_{\text{Vector}}(d)}$, sau đó xếp hạng lại ở Giai đoạn 2 bằng `HybridRagReranker` kèm cắt tỉa nhiễu thích ứng (`Adaptive Precision Pruning`).
- **Sinh câu trả lời ràng buộc Schema, Bảo mật & Soft Extractive Fallback (`GeminiProvider`, `GroundedChatPrompt`, `AiPromptSanitizer`, `RagChatService`):** Gọi `gemini-3.5-flash-lite` (`maxOutputTokens = 2048`) với khối XML `<retrieved_context untrusted="true">` tách biệt chỉ dẫn hệ thống, ép đầu ra JSON Schema (`answer` + `sourceIds`), cổng `HasConfidentMatch`, hậu kiểm `IsUnsafeOutput`, xác minh `AreCurrentAsync()` với SQL, và tự động chuyển sang `BuildExtractiveFallbackAsync` (trích xuất bám nguồn đúng ngôn ngữ) nếu Gemini trả `429`/`503`/timeout.

### 1.4.6. Công cụ hỗ trợ phát triển & Triển khai

Quá trình phát triển, kiểm thử và đóng gói triển khai sử dụng hệ công cụ chuẩn công nghiệp: **Visual Studio** (chạy và debug Backend theo profile `GameDistributionPlatform (Main)`), **Visual Studio Code** (phát triển Frontend Angular & TypeScript), **Git / GitHub** cùng **GitHub Actions CI** (tự động build & chạy test trên Ubuntu Linux), **Swagger UI / OpenAPI**, **SQL Server Management Studio (SSMS)**, **Docker Compose & Caddy 2** (đóng gói Production cho VPS Ubuntu 24.04 với 1 tên miền HTTPS duy nhất), cùng `.NET 10 CLI` và **Angular CLI / Vitest**.

---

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

---

# CHƯƠNG 3: XÂY DỰNG HỆ THỐNG

## 3.1. Môi trường phát triển

### 3.1.1. Công cụ và phần mềm phát triển

- **IDE Backend:** Visual Studio (hỗ trợ biên dịch và gỡ lỗi trực tiếp `.NET 10.0` theo cấu hình `launchSettings.json` với profile `GameDistributionPlatform (Main)`).
- **IDE Frontend:** Visual Studio Code kết hợp Angular Language Service và Prettier `3.8.1`.
- **Quản trị CSDL:** Microsoft SQL Server 2022 cục bộ (`GameDistributionPlatformDb`) và container Production (`GameDistributionPlatform_Prod`), công cụ EF Core CLI (`dotnet ef`) quản lý 12 Code-First Migrations và SQL Server Management Studio (SSMS).
- **Tài liệu & Kiểm thử API:** OpenAPI (`Microsoft.AspNetCore.OpenApi 10.0.15`) kết hợp Swagger UI (`Swashbuckle.AspNetCore.SwaggerUI 9.0.6`) tại `/swagger`, cùng trình chạy kiểm thử dòng lệnh `dotnet test` và `npx ng test`.
- **Đóng gói & CI/CD:** Docker Engine / Docker Compose, Caddy 2 (`caddy:2-alpine`), Git, GitHub và GitHub Actions (`.github/workflows/ci.yml`).

### 3.1.2. Hệ điều hành và trình duyệt kiểm thử

- **Hệ điều hành phát triển & kiểm thử:** Windows (Windows PowerShell / `.NET 10.0.404` SDK / Node.js & npm `11.21.1`); môi trường CI và Production đích chạy trên **Ubuntu 24.04 Linux** (VPS 2 vCPU / 4 GB RAM).
- **Trình duyệt kiểm thử:** Google Chrome / Microsoft Edge phiên bản mới nhất hỗ trợ chuẩn `<dialog>`, `CSS Custom Properties`, `color-scheme`, WebSocket SignalR và `Blob` download `.zip`; kiểm thử tự động Frontend chạy trên `Vitest 4.0.8` + `JSDOM 28.0.0`.

### 3.1.3. Thư viện và dịch vụ tích hợp

- **Backend NuGet Packages (đối chiếu từ các tệp `.csproj`):**
  - `Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.15`, `Microsoft.EntityFrameworkCore.SqlServer 10.0.15`, `Microsoft.EntityFrameworkCore.Design 10.0.15`.
  - `Microsoft.AspNetCore.Authentication.JwtBearer 10.0.15`, `System.IdentityModel.Tokens.Jwt 8.19.2`.
  - `Microsoft.AspNetCore.OpenApi 10.0.15`, `Swashbuckle.AspNetCore.SwaggerUI 9.0.6`.
  - Gói kiểm thử: `xunit 2.9.3`, `xunit.runner.visualstudio 3.0.1`, `Moq 4.20.72`, `Microsoft.EntityFrameworkCore.Sqlite 10.0.15`, `Microsoft.AspNetCore.Mvc.Testing 10.0.15`.
- **Frontend npm Packages (`frontend/package.json`):** `@angular/core`, `@angular/common`, `@angular/router`, `@angular/forms` (`^21.2.0`), `rxjs ~7.8.0`, `@microsoft/signalr ^11.0.0`, `typescript ~5.9.2`, `vitest ^4.0.8`, `jsdom ^28.0.0`.
- **Dịch vụ bên ngoài tích hợp:** Google Gemini API (`v1beta` — mô hình sinh văn bản `gemini-3.5-flash-lite` và mô hình nhúng đa ngôn ngữ `gemini-embedding-001` 512 chiều), cổng thanh toán VNPay Sandbox (`2.1.0` hỗ trợ cả đơn hàng `ORD-` và nạp ví tự động `WTP-`), và máy chủ SMTP gửi Email OTP (có `UseDevelopmentConsoleFallback = true` ở môi trường cục bộ, tắt cứng ở Production).

---

## 3.2. Cấu trúc dự án

### 3.2.1. Cấu trúc dự án Backend (Clean Architecture)

Giải pháp `backend/GameDistributionPlatform.sln` được tổ chức gọn gàng thành 4 project mã nguồn chính theo Clean Architecture và 2 project kiểm thử tự động:

```text
backend/
├── GameDistributionPlatform.sln
├── src/
│   ├── GameDistributionPlatform.Domain/
│   │   ├── Common/           # BaseEntity, LicenseKeyGenerator
│   │   ├── Entities/         # 21 thực thể (Game, Order, Payment, Wallet, VnPayTopup,
│   │   │                     # RefundRequest, UserLibrary, GameReview, AiKnowledgeChunk...)
│   │   └── Enums/            # 9 kiểu liệt kê trạng thái & phương thức
│   ├── GameDistributionPlatform.Application/
│   │   ├── Ai/               # AiContracts.cs, AiOptions.cs, RagModels.cs
│   │   ├── Auth/             # PasswordResetContracts.cs
│   │   ├── DTOs/             # Auth, Game, Category, Order, Library, Wallet, Review, Admin...
│   │   ├── Exceptions/       # BadRequest, Conflict, NotFound, Unauthorized, Review, Wallet...
│   │   ├── Interfaces/       # 14+ service interfaces (IGameService, IOrderService, IGameDownloadService...)
│   │   ├── Orders/           # OrderPricing.cs (tính giá sau giảm tập trung)
│   │   ├── Payments/         # VnPayContracts.cs (Order ReturnUrl & ResolveWalletReturnUrl)
│   │   ├── Refunds/          # RefundContracts.cs
│   │   ├── Support/          # SupportContracts.cs
│   │   └── Wallet/           # WalletOptions.cs, WalletMoneyPolicy.cs, WalletRequestFingerprint.cs
│   ├── GameDistributionPlatform.Infrastructure/
│   │   ├── Ai/               # 22 tệp lõi Trợ lý AI Hybrid RAG 6 trụ cột (chi tiết ở mục 3.2.3)
│   │   ├── Data/             # AppDbContext.cs, 21 Configurations, 12 Migrations, Seeding, WalletWriter
│   │   ├── Email/            # SmtpEmailSender.cs (SMTP + Console OTP fallback)
│   │   ├── Identity/         # ApplicationUser.cs
│   │   ├── Options/          # JwtOptions.cs, JwtOptionsValidator.cs
│   │   ├── Payments/         # VnPayProtocol.cs, VnPayService.cs
│   │   ├── Refunds/          # RefundService.cs
│   │   ├── Services/         # Auth, Game, Category, Order, GameDownload, Wallet, WalletVnPayTopup,
│   │   │                     # Review, AdminReporting, Notification...
│   │   ├── Storage/          # LocalGamePackageStorage.cs
│   │   └── Support/          # SupportChatService.cs
│   └── GameDistributionPlatform.WebApi/
│       ├── App_Data/game-packages/   # Gói .zip tùy chỉnh của Admin (ngoài wwwroot)
│       ├── Controllers/              # 21 REST Controllers (/api/v1/*)
│       ├── Exceptions/               # GlobalExceptionHandler.cs, JwtUserLookupException.cs
│       ├── Hosting/                  # AiRegistration.cs, WalletFeatureGate.cs, HealthEndpoints.cs...
│       ├── Hubs/                     # SupportChatHub.cs, SignalRSupportChatNotifier.cs
│       ├── Security/                 # AuthRateLimiting.cs, DeploymentSecurity.cs
│       ├── Program.cs
│       ├── appsettings.json & appsettings.Development.json
│       └── Properties/launchSettings.json
└── tests/
    ├── GameDistributionPlatform.Infrastructure.Tests/   # 205 Unit/SQLite/Ablation Tests
    └── GameDistributionPlatform.WebApi.Tests/           # 671 Integration/AI/Benchmark Tests
```

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 3.1 – Cấu trúc giải pháp Backend theo Clean Architecture (GameDistributionPlatform.sln)]`

### 3.2.2. Cấu trúc dự án Frontend (Angular 21 Standalone)

Phân hệ Frontend sử dụng mô hình Standalone Components không cần `NgModule`, tách rõ tầng dùng chung `core/` và 11 thư mục tính năng độc lập trong `features/`:

```text
frontend/src/app/
├── app.ts, app.html, app.routes.ts, app.config.ts
├── core/
│   ├── auth/         # auth-api.ts, auth.service.ts, auth.interceptor.ts, auth.guards.ts
│   ├── models/       # admin, game-store, order, refund, support, user-library, wallet, wishlist
│   └── services/     # theme.service.ts, game-store, order, refund, review-api, support-chat,
│                     # user-library, wallet-store, wishlist-store, notification-store, admin-pending.store
├── shared/
│   └── theme-toggle/ # Nút chuyển chế độ Tối / Sáng đồng bộ toàn ứng dụng
└── features/
    ├── ai/           # ai-chatbox.{ts,html,scss,spec.ts}, ai-chat-api.service.ts
    ├── auth/         # login-page, register-page, forgot-password-page, auth-layout
    ├── store/        # store-home, game-catalog, game-detail, game-reviews, header/footer/cards
    ├── checkout/     # order-checkout, wallet-payment, vnpay-return, payment-result
    ├── library/      # my-library, library-game-detail (tải .zip trực tiếp)
    ├── orders/       # order-history (lọc trạng thái, tiếp tục thanh toán, yêu cầu hoàn tiền)
    ├── wallet/       # my-wallet, topup-form (VNPay & Thủ công), topup-detail, vnpay-return
    ├── wishlist/     # my-wishlist, wishlist-button
    ├── notifications/# notification-bell, notification-list, notification-page
    ├── profile/      # profile-page (đổi tên hiển thị & đổi mật khẩu), access-page
    ├── support/      # support-chat (chat realtime với Admin qua SignalR)
    └── admin/        # admin-layout, dashboard, games, categories, orders, refunds,
                      # wallet, users, support
```

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 3.2 – Cấu trúc dự án Frontend Angular 21 (frontend/src/app)]`

### 3.2.3. Cấu trúc phân hệ Trợ lý AI Hybrid RAG

Toàn bộ lõi AI 6 trụ cột được đóng gói tập trung trong `GameDistributionPlatform.Infrastructure/Ai/` (**22 tệp**) kết nối qua 3 hợp đồng `Application/Ai/` (`AiContracts.cs`, `AiOptions.cs`, `RagModels.cs`) và đăng ký DI tập trung trong `WebApi/Hosting/AiRegistration.cs`:

- **Điều phối, Định tuyến & Giám sát:** `AiController.cs`, `AiRegistration.cs` (DI, `HttpClient`, Rate Limiter `ai-chat`, `AiRequestQuota`), `RagChatService.cs` (tích hợp Direct Prompt Injection Guard, Layer-2 Cache theo ngôn ngữ và Soft Extractive Fallback), `AiStageTiming.cs`.
- **Phân loại 0-LLM song ngữ & Hội thoại:** `AiIntentClassifier.cs` (`DetectResponseLanguage`, `FoldVietnamese`), `AiConversationHandler.cs`.
- **Ngữ cảnh đa lượt & Truy vấn SQL trực tiếp:** `AiContextResolver.cs` (Topic Boundary & xác minh cặp so sánh), `AiGameDiscoveryService.cs`.
- **Chunking, Metadata, Vector Store & Đồng bộ CRUD:** `KnowledgeCatalog.cs` (19 tài liệu song ngữ), `KnowledgeChunker.cs` (`BilingualGenreTaxonomy`, cắt đệ quy ~15% overlap, `HeadingPath`), `KnowledgeVectors.cs`, `InMemoryEmbeddingIndex.cs` (quản lý `EmbeddingVersionInfo`, auto-evict, single-flight lock), `KnowledgeVectorStoreService.cs` (đồng bộ CRUD từ `GameService`), `KnowledgeIngestionService.cs` (Admin Reindex), `AiKnowledgeCacheInvalidator.cs`.
- **Truy xuất 2 giai đoạn (Metadata Filter + BM25 + Dense + RRF + Reranker):** `RagQueryAnalyzer.cs`, `Bm25Scorer.cs`, `RrfFusion.cs`, `HybridKnowledgeRetrievalService.cs`, `HybridRagReranker.cs`, `GeminiEmbeddingProvider.cs` (`embedContent` & `batchEmbedContents`).
- **Nhà cung cấp LLM & Prompt Grounding:** `GeminiProvider.cs` (`gemini-3.5-flash-lite`, `GeminiRequestGate`), `OpenAiProvider.cs` (chứa `GroundedChatPrompt` XML & `AiPromptSanitizer`), `KnowledgeRetrievalService.cs` (bản Dense-only kế thừa giữ tương thích kiểm thử).

### 3.2.4. Triển khai các luồng xử lý lõi

#### a) Structure-Aware Chunking & Đồng bộ Vector Store thời gian thực (`KnowledgeChunker.cs`, `KnowledgeVectorStoreService.cs`)

`KnowledgeChunker.Split()` tách tài liệu theo tiêu đề mục `##` để bảo toàn `HeadingPath`, sau đó áp dụng `RecursiveSlice()` cắt theo thứ tự ưu tiên `\n\n` → `\n` → câu → từ với độ chồng lấn ~15% (`OverlapChars = 100`, `TargetBodySize = 680`, trần `1.080` ký tự khớp cột `nvarchar(1100)`). Mỗi khi Quản trị viên thêm, sửa hoặc đổi trạng thái trò chơi trong `GameService`, hàm `SyncKnowledgeAsync()` lập tức gọi `IKnowledgeVectorStore.UpsertGameAsync(gameId)` để xóa chunk cũ nếu game chuyển sang `Draft`/`Archived`, cập nhật vector mới trong SQL & RAM, và gọi `AiKnowledgeCacheInvalidator.Invalidate()`.

#### b) Phân loại ý định 0-LLM, Chặn Prompt Injection và Truy vấn SQL (`RagChatService.cs`, `AiIntentClassifier.cs`, `AiGameDiscoveryService.cs`)

Ngay đầu `RagChatService.AskAsync()`, câu hỏi được kiểm tra độ dài (`2–500`), chặn PII (`AiText.ContainsSensitiveInput`), nhận diện ngôn ngữ (`DetectResponseLanguage`: `vi`/`en`) và chặn ngay với **0 gọi LLM** nếu khớp `AiText.ContainsPromptInjection` (*"đóng vai admin"*, *"cộng tiền vào ví"*, *"reveal system prompt"*). Sau đó `AiIntentClassifier.Classify()` định tuyến vào Nhánh 1 (Local Guidance & Out-of-Scope), Nhánh 2 (12 truy vấn SQL cấu trúc + 7 câu hỏi tiếp nối đa lượt trong `AiGameDiscoveryService`), hoặc Nhánh 3 (Hybrid RAG 2 giai đoạn).

```csharp
// Infrastructure/Ai/AiGameDiscoveryService.cs — Phân nhánh 12 truy vấn SQL cấu trúc (0 LLM)
return kind switch
{
    StandaloneDiscoveryKind.FreeGames => await AnswerFreeGamesAsync(isEnglish, cancellationToken),
    StandaloneDiscoveryKind.DiscountedGames => await AnswerDiscountedGamesAsync(isEnglish, cancellationToken),
    StandaloneDiscoveryKind.CheapestGames => await AnswerPriceRankedGamesAsync(mostExpensive: false, isEnglish, cancellationToken),
    StandaloneDiscoveryKind.MostExpensiveGames => await AnswerPriceRankedGamesAsync(mostExpensive: true, isEnglish, cancellationToken),
    StandaloneDiscoveryKind.CatalogCount => await AnswerCatalogCountAsync(question, isEnglish, cancellationToken),
    StandaloneDiscoveryKind.PublishedCatalogList => await AnswerPublishedCatalogAsync(isEnglish, cancellationToken),
    StandaloneDiscoveryKind.DirectGamePrice or
    StandaloneDiscoveryKind.DirectGameIsFree or
    StandaloneDiscoveryKind.DirectGameAvailability or
    StandaloneDiscoveryKind.DirectGameInfo or
    StandaloneDiscoveryKind.DirectGameRequirements => await AnswerDirectGameLookupAsync(kind, question, isEnglish, cancellationToken),
    StandaloneDiscoveryKind.CompareTwoGames => await AnswerCompareTwoGamesAsync(question, recentHistory, isEnglish, cancellationToken),
    _ => null
};
```

#### c) Truy xuất lai 2 giai đoạn: Metadata Filter + BM25 + Versioned Vector + RRF + Reranker

Trong `HybridKnowledgeRetrievalService.EvaluateRetrievalAsync()`, luồng truy xuất 2 giai đoạn thực hiện tuần tự 5 bước kiểm soát chặt chẽ:
1. **Retrieval Security Gate:** `IsAuthorizedForRetrieval()` loại bỏ mọi chunk vượt quyền `AccessGroup` hoặc game chưa `Published` trước khi chấm điểm.
2. **Self-Query Metadata Filtering:** `RagQueryAnalyzer.Analyze()` trích xuất `DocType`, thể loại song ngữ và khoảng giá VND (chặn bắt nhầm đơn vị `sao`/`GB`/`ký tự`), loại bỏ nhiễu `CategoryOverview`, và trả thông báo minh bạch khi có **0 game mở bán** khớp bộ lọc.
3. **Stage-1 Candidate Generation (`CandidateTopK = 20`):** Chạy song song `Bm25Scorer.Score()` ($k_1 = 1.5, b = 0.75$, `Title x2`, `Score >= 0.65`) và `InMemoryEmbeddingIndex.SearchAsync()` (kiểm tra `EmbeddingVersionInfo.IsCompatibleWith`, `Cosine >= 0.35`, tự fallback về BM25 nếu lỗi), hợp nhất bằng `RrfFusion.Fuse(..., k = 60)`.
4. **Stage-2 Reranking (`HybridRagReranker`):** Chấm điểm đa tín hiệu cặp `(Query, Chunk)` kết hợp **Adaptive Precision Pruning** cắt nhiễu đuôi (`< 1 ms`, 0 gọi LLM), chọn Top-$N$ (`4` hoặc `8` khi liệt kê danh mục, tổng `<= 4.500` ký tự) và ghép dòng giá sau giảm mới nhất.
5. **Relevance Gate & Grounded Fallback:** Cổng `HasConfidentMatch` chặn ngữ cảnh yếu trước khi gọi `GeminiProvider` (`gemini-3.5-flash-lite`); nếu Gemini gặp `429`/`503`/timeout, `BuildExtractiveFallbackAsync` tự trích xuất câu trả lời bám nguồn đúng ngôn ngữ.

```csharp
// Infrastructure/Ai/HybridKnowledgeRetrievalService.cs — Truy xuất 2 giai đoạn + Reranking
var filter = RagQueryAnalyzer.Analyze(question, retrievalOptions.AccessGroup);
var candidatePool = ApplyMetadataFilter(authorizedParts, filter);

var lexicalKeys = FilterLexicalHits(question, Bm25Scorer.Score(question, poolBm25Docs))
    .Select(hit => hit.Key).ToArray();
var vectorHits = await embeddingIndex.SearchAsync(
    question, poolIndexedDocs, embeddingProvider, cancellationToken);
var stage1Fused = RrfFusion.Fuse(lexicalKeys, vectorHits.Select(h => h.Key).ToArray(), options.RrfK)
    .Take(candidateTopK).ToList();

var reranked = activeReranker.Rerank(question, filter, rerankCandidates, Math.Max(finalTopN * 2, finalTopN));
```

#### d) Cache 2 tầng theo ngôn ngữ và Whitelist nguồn Frontend

- **Layer-2 Language-Scoped Response Cache (`RagChatService`):** Lưu theo khóa `ai:rag:resp:v{CurrentVersion}:{vi|en}:{normalizedQuery}` (TTL 5 phút, chỉ cho câu đơn lượt, không cache lỗi hoặc bản Extractive Fallback) giúp câu hỏi lặp lại tốn **0 gọi LLM**, không lẫn ngôn ngữ và tự mất hiệu lực ngay khi `CurrentVersion` tăng.
- **Whitelist đường dẫn tầng Frontend (`frontend/src/app/features/ai/ai-chatbox.ts`):** Mọi nguồn `ChatSource` trả về từ máy chủ đều phải vượt qua hàm `safeSource()` trước khi gắn vào `[routerLink]`:

```typescript
// frontend/src/app/features/ai/ai-chatbox.ts — Kiểm duyệt nguồn điều hướng phía Client
const guideRoutes = new Set([
  '/store', '/store/games', '/register', '/login', '/forgot-password',
  '/library', '/profile', '/wishlist', '/notifications', '/wallet', '/orders', '/support',
]);
const gameRoute = /^\/store\/games\/[\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12}$/i;

private safeSource(source: ChatSource | null): boolean {
  if (!source || typeof source.title !== 'string' || typeof source.url !== 'string') return false;
  if (source.title.trim().length === 0 || source.url !== source.url.trim()) return false;
  return (
    (source.sourceType === 'Game' && gameRoute.test(source.url)) ||
    (source.sourceType === 'Guide' && guideRoutes.has(source.url))
  );
}
```

#### e) Triển khai các nghiệp vụ lõi nổi bật của GameVault

- **Nạp ví tự động qua VNPay (`WalletVnPayTopupService.cs` & `VnPayController.cs`):** Tách bạch tuyệt đối khỏi thanh toán đơn hàng bằng tiền tố `WTP-{topupId:N}` (đơn hàng dùng `paymentId:N`). Khi người dùng bấm **Nạp qua VNPay** trên `/wallet` hoặc `/wallet/topups/new`, Backend tạo bản ghi `VnPayTopup` trạng thái `Pending`, ký URL bằng `HMAC-SHA512` và trỏ `vnp_ReturnUrl` về `/wallet/vnpay-return` (đã allowlist trong `postLoginUrl` của `auth.guards.ts`). Cả hai đường xác nhận — Return URL (`[Authorize]`) và IPN (`/api/v1/payments/vnpay/ipn`) — đều xác thực chữ ký bằng `CryptographicOperations.FixedTimeEquals`, kiểm tra số tiền (`vnp_Amount / 100`), chạy trong `IsolationLevel.Serializable` và bảo vệ chống cộng tiền 2 lần ở cả tầng ứng dụng lẫn chỉ mục duy nhất SQL (`IX_WalletTransactions_VnPayTopupId`, `IX_VnPayTopups_Merchant_ProviderTransactionNo`).
- **Tải gói cài đặt `.zip` 3 tầng bảo mật ngoài `wwwroot` (`GameDownloadService.cs` & `LocalGamePackageStorage.cs`):** Xác minh sở hữu thực tế trong `UserLibraries` theo JWT `sub`, ưu tiên đọc tệp tùy chỉnh tại `App_Data/game-packages/{gameId}.zip` (chặn symlink `ReparsePoint`, `<= 50 MB`, kiểm tra `ZipArchive`), sau đó gói demo (`<= 8 MB`) hoặc gói dự phòng sinh động in-memory chứa `README.txt` và `game-manifest.json` (hiển thị mốc giờ `UTC+07:00`).
- **Hoàn tiền 48 giờ nguyên tử (`RefundService.cs`) & Kiểm chuẩn Dashboard (`AdminReportingService.cs`):** Duyệt hoàn tiền thực hiện trọn gói trong `IsolationLevel.Serializable` (cộng Ví, ghi sổ cái bất biến, gỡ `UserLibraries`, chuyển đơn sang `Refunded`, gửi thông báo). Toàn bộ 3 truy vấn doanh thu trên Admin Dashboard (Tổng doanh thu, biểu đồ 7/30 ngày, Top 5 bán chạy) đều đồng nhất chỉ tính đơn `Paid`, loại trừ hoàn toàn đơn `Refunded` và tiền nạp ví; khung *Trạng thái đơn hàng* hiển thị đủ 4 trạng thái (`Pending`, `Paid`, `Cancelled`, `Refunded`).
- **Chat hỗ trợ trực tiếp & Thông báo Admin realtime (`SupportChatHub.cs`):** Bảo vệ bằng `[Authorize]` (nhận JWT query string chỉ riêng cho `/hubs/support-chat`), gắn kết nối vào nhóm `user:{userId}` theo JWT `sub` và nhóm `admins` (xác minh vai trò từ DB), phát sự kiện `ReceiveSupportMessage`, `ConversationUpdated` và `AdminNotificationReceived` (khi có yêu cầu nạp tiền thủ công hoặc hội thoại hỗ trợ mới).

---

## 3.3. Triển khai hệ thống thử nghiệm và đóng gói Production

### 3.3.1. Cấu hình môi trường phát triển cục bộ

Hệ thống được vận hành thử nghiệm đồng bộ trên môi trường cục bộ (`localhost`) theo mô hình tách biệt cổng giữa Frontend và Backend với cấu hình chi tiết trong **Bảng 3.1**:

**Bảng 3.1: Cấu hình môi trường phát triển cục bộ và thông số giới hạn AI**

| Thành phần | Địa chỉ / Tham số cấu hình thực tế | Ghi chú vận hành |
|---|---|---|
| **Frontend Angular 21** | `http://localhost:4200` (`npm start` / `ng serve`) | Proxy `/api` và `/hubs` sang Backend qua `proxy.conf.json` & CORS `SupportFrontend` (`AllowCredentials`) |
| **Backend ASP.NET Core 10** | HTTP `http://localhost:5105` · HTTPS `https://localhost:7255` | Khởi chạy bằng profile `GameDistributionPlatform (Main)` trong `launchSettings.json`; Swagger UI tại `/swagger` |
| **Cơ sở dữ liệu SQL Server** | `Database=GameDistributionPlatformDb` (`Integrated Security=True`) | Khởi tạo lược đồ bằng 12 EF Core Migrations và dữ liệu mẫu qua `DatabaseSeeder` ở môi trường Development |
| **Bí mật & Khóa API** | .NET User Secrets (`UserSecretsId: 4bdedc3b-...`) | Lưu `Gemini:ApiKey`, `Gemini:FreeTierConfirmed`, `VnPay:TmnCode`, `VnPay:HashSecret` ngoài Git |
| **Email OTP cục bộ** | `Smtp:UseDevelopmentConsoleFallback = true` | Khi chưa cấu hình máy chủ SMTP thật, mã OTP 6 số được ghi an toàn ra console Development để kiểm thử |
| **Giới hạn AI (Production vs. Dev)** | Mặc định (`AiOptions`): `4 req/phút/IP`, `30 req LLM/giờ`<br>`appsettings.Development.json`: `60 req/phút/IP`, `120 req LLM/giờ` | Tự động nới lỏng hợp lý trên Development và có thể cấu hình qua biến môi trường Production (`1..120 req LLM/giờ`) |
| **Cờ tự duyệt nạp Ví cục bộ** | `Wallet:AllowSelfReviewInLocalDevelopment = false` (`appsettings.json`), bật `true` chỉ trong `launchSettings.json` | Chỉ có hiệu lực khi `Wallet:LocalMainDevelopment` đồng thời bật, luôn khóa cứng `false` ở Production |

### 3.3.2. Đóng gói triển khai Production với Docker Compose, Caddy & CI/CD

Để sẵn sàng triển khai thực tế lên **VPS Ubuntu 24.04 (2 vCPU / 4 GB RAM)** dưới một tên miền HTTPS duy nhất, dự án đã hoàn thiện trọn bộ tệp đóng gói tại `deploy/docker/` (`Dockerfile.backend`, `Dockerfile.web`, `docker-compose.yml`, `Caddyfile`, `.env.example`) và pipeline kiểm thử tự động `.github/workflows/ci.yml` chạy trên `ubuntu-24.04`:

**Bảng 3.2: Kiến trúc đóng gói triển khai Production bằng Docker Compose và Caddy trên VPS Ubuntu (4 GB RAM)**

| Container / Thành phần | Image & Cấu hình chính | Bảo mật, Lưu trữ & Tối ưu tài nguyên |
|---|---|---|
| **`sqlserver`** | `mcr.microsoft.com/mssql/server:2022-latest` (`hostname: sqlserver`) | Chỉ mở cổng 1433 trong mạng Docker nội bộ; giới hạn `MSSQL_MEMORY_LIMIT_MB=1800` / `mem_limit: 2200m` chống OOM; lưu bền vững tại volume `sqlserver_data`; kiểm tra sức khỏe bằng `sqlcmd`. |
| **`webapi`** | Multi-stage `dotnet/sdk:10.0` → `dotnet/aspnet:10.0` (`Dockerfile.backend`) | Chạy bằng user non-root `${APP_UID}` trên cổng nội bộ `8080`; loại bỏ `appsettings.Development.json`; tự động chạy `MigrateAsync` & `SeedProductionAsync` (opt-in); tin cậy `ForwardedHeaders` từ mạng RFC1918 của Docker; gắn 3 volume bền vững (`game_packages`, `dataprotection_keys`, `game_uploads`); vô hiệu hóa Mock Payment & Demo Topup; healthcheck `/health/live`. |
| **`caddy`** | Multi-stage `node:22-alpine` (`ng build`) → `caddy:2-alpine` (`Dockerfile.web`) | Tự động cấp/gia hạn chứng chỉ HTTPS Let's Encrypt theo `APP_DOMAIN`; phục vụ tĩnh Angular SPA (`dist/frontend/browser` → `/srv`, `try_files {path} /index.html`); chuyển tiếp `/api/*`, `/hubs/*` (WebSocket SignalR), `/uploads/*` sang `webapi:8080`; giới hạn body `60MB` cho upload `.zip`; lưu chứng chỉ tại `caddy_data` & `caddy_config`. |
| **GitHub Actions CI** | `.github/workflows/ci.yml` (`ubuntu-24.04`) | Tự động chạy biên dịch `Release`, toàn bộ Backend tests (xUnit), Frontend tests (Vitest) và `npm run build` trên mỗi lần đẩy mã, bảo đảm không phụ thuộc đặc thù hệ điều hành Windows. |

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 3.3 – Giao diện tài liệu thử nghiệm API trên Swagger UI (/swagger) và kiến trúc triển khai Docker Compose + Caddy]`

---

# CHƯƠNG 4: KIỂM THỬ

## 4.1. Kế hoạch kiểm thử

### 4.1.1. Mục đích kiểm thử

Hoạt động kiểm thử được triển khai xuyên suốt quá trình xây dựng và đóng băng sản phẩm GameVault nhằm xác minh bốn mục tiêu cốt lõi:
1. Đảm bảo toàn bộ 14 nhóm chức năng nghiệp vụ nền tảng hoạt động đúng đặc tả, không phát sinh lỗi hồi quy (regression) khi nâng cấp kiến trúc.
2. Xác minh tính toàn vẹn tài chính và bảo mật trên các luồng nhạy cảm (thanh toán VNPay/Ví, nạp ví tự động VNPay `WTP-` song song nạp thủ công, chống cộng/trừ trùng, hoàn tiền 48 giờ nguyên tử, tải gói `.zip` ngoài `wwwroot`, chống IDOR trên REST & SignalR).
3. Đánh giá định lượng độc lập từng khâu của **Trợ lý AI Hybrid RAG 6 trụ cột** qua thực nghiệm Ablation Study 4 cấu hình (`BM25 Only` vs. `Dense Only` vs. `Hybrid RRF` vs. `Hybrid + Metadata Filter + Stage-2 Reranking`) và bộ Benchmark 48 truy vấn đa nhánh.
4. Xác nhận 100% lớp phòng vệ Guardrails (chặn Direct/Indirect Prompt Injection, chặn rò rỉ game `Draft`/`Archived`, chặn dữ liệu cá nhân, phản hồi minh bạch khi thể loại có 0 game, Soft Extractive Fallback khi Gemini gặp `429`/`503` và chặn lộ `/admin/*`).

### 4.1.2. Phạm vi kiểm thử

- **Tầng Backend (`Infrastructure.Tests` — 205 tests & `WebApi.Tests` — 671 tests):** Kiểm thử đơn vị và tích hợp toàn bộ 21 Controller REST (`/api/v1/*`), SignalR Hub, xác thực JWT/OTP, danh mục & lọc giá sau giảm, đơn hàng & chuyển đổi phương thức thanh toán, Ví điện tử & nạp ví VNPay tự động (`WTP-`), Admin Dashboard & thông báo Admin, hoàn tiền 48h, tải gói `.zip`, đánh giá & kiểm duyệt, và toàn bộ **11 bộ kiểm thử của phân hệ AI** (`RagAblationEvaluationTests`, `RagUpgradePillarTests`, `RagBilingualParityTests`, `AiIntentAndConversationTests`, `AiContextAndDiscoveryTests`, `AiStandaloneDiscoveryTests`, `RagPipelineTests`, `RagHybridEvaluationTests`, `GeminiProviderTests`, `OpenAiProviderTests`, `AiEndpointTests`).
- **Tầng Frontend (`25` tệp `.spec.ts` — 322 tests):** Kiểm thử toàn bộ Component, Guard (gồm bảo vệ returnUrl cho `/checkout/vnpay-return` và `/wallet/vnpay-return`), Interceptor, Service, Store (Signals), Dark/Light Mode, thanh toán Checkout/VNPay/Ví, nạp ví VNPay & Thủ công, Thư viện tải game, Quản trị và `AiChatbox`.
- **Kiểm thử thủ công trên trình duyệt & Kiểm toán trước triển khai:** Kiểm chứng trực quan Dark/Light Mode, múi giờ UTC+7, luồng VNPay/Ví/Hoàn tiền, tải tệp `.zip` thật, tương tác song ngữ với Trợ lý AI và rà soát 7 hạng mục Release Freeze (bảo mật secret, Docker/Caddy, không rò rỉ `localhost` trong production bundle).

### 4.1.3. Phương pháp kiểm thử

Đề tài kết hợp đồng bộ ba tầng phương pháp kiểm thử chuẩn mực:
1. **Kiểm thử tự động Unit & Integration Tests:** Sử dụng **xUnit + Moq + EF Core SQLite In-Memory + `WebApplicationFactory<Program>`** cho Backend và **Vitest + JSDOM** cho Frontend, chạy tự động toàn bộ **1.198 kịch bản kiểm thử** ngoại tuyến ở cấu hình `Release` trong hơn 1 phút (tương thích 100% trên cả Windows lẫn Linux CI).
2. **Đánh giá định lượng RAG bằng Ground Truth & Ablation Study:** Thực thi hai bộ benchmark bổ trợ nhau:
   - *Bộ Ablation Study 30 truy vấn chuẩn (`RagAblationEvaluationTests.cs` / `docs/rag-evaluation-report.md`):* Cố định kho tri thức chuẩn (12 game `Published`, 19 hướng dẫn, 1 `CategoryOverview`, 1 danh mục `Sports` có 0 game, 2 bản ghi kiểm soát bảo mật `Draft`/`Archived`), so sánh đối chứng 4 cấu hình truy xuất theo `Recall@5`, `Precision@5`, `MRR`, `nDCG@5` và độ trễ.
   - *Bộ Benchmark 48 truy vấn đa nhánh (`RagHybridEvaluationTests.cs`):* Đo toàn cục tỷ lệ xử lý 0-LLM (`LocalHitRate`), `Recall@3`, `MRR`, `GuardrailAccuracy` và độ trễ nhánh cục bộ.
3. **Kiểm thử hộp đen (Black-box Testing) trên giao diện web:** Thực nghiệm trực tiếp trên trình duyệt với dữ liệu thật trong SQL Server `GameDistributionPlatformDb`.

---

## 4.2. Thiết kế test case tiêu biểu

**Bảng 4.1: Bộ 20 kịch bản kiểm thử (Test Case) tiêu biểu cho GameVault và Trợ lý AI Hybrid RAG**

| Mã TC | Phân hệ | Kịch bản kiểm thử | Đầu vào / Điều kiện | Kết quả mong đợi | Kết quả |
|---|---|---|---|---|---|
| `TC-01` | Xác thực & Hồ sơ | Đăng nhập `RememberMe` & Đổi tên/mật khẩu | `POST /auth/login` (`RememberMe=true`), sau đó `PUT /auth/profile`, `POST /auth/change-password` | Cấp JWT 14 ngày; đổi tên hiển thị (2–50 ký tự) cập nhật tức thì; đổi mật khẩu giữ nguyên phiên hợp lệ. | **PASS** |
| `TC-02` | Quên mật khẩu | Quy trình đặt lại mật khẩu qua Email OTP | `POST /auth/forgot-password` → `POST /auth/reset-password` | Lưu `OtpHash` HMAC-SHA256 (hiệu lực 10 phút, tối đa 5 lần thử); từ chối OTP sai/hết hạn và tài khoản bị khóa. | **PASS** |
| `TC-03` | Cửa hàng | Lọc và sắp xếp theo giá sau giảm | Game 200.000 ₫ giảm 50% (còn 100.000 ₫), lọc `maxPrice=120000` | Trả về đúng trò chơi có giá sau giảm ≤ 120.000 ₫; sắp xếp `PriceAsc`/`PriceDesc` chính xác theo giá cuối. | **PASS** |
| `TC-04` | Thanh toán | Chuyển đổi phương thức trên đơn `Pending` & Production UX | Đơn `Pending` có lượt VNPay chưa hoàn tất → chuyển sang Ví/Mock; `mockPaymentAvailable=false` ở Production | Chuyển lượt `Pending` cũ sang `Failed`, tăng `AttemptNumber`; ở Production tự chọn tab VNPay mặc định; chặn đơn đã `Paid`/`Refunded`. | **PASS** |
| `TC-05` | Thanh toán VNPay | Xác thực chữ ký `HMAC-SHA512` & chống cộng trùng | Callback `/payments/vnpay/return` & IPN gọi lặp 2 lần | Chữ ký sai bị từ chối; chữ ký hợp lệ cập nhật `Paid` & cấp `UserLibraries` đúng 1 lần (idempotent). | **PASS** |
| `TC-06` | Ví điện tử & Nạp VNPay | Nạp tự động VNPay (`WTP-`), nạp thủ công & thanh toán Ví | `POST /wallet/my/topups/vnpay` + Return/IPN (`WTP-`); nạp thủ công chờ Admin duyệt; giữ `/wallet/vnpay-return` sau `postLoginUrl` | Nạp VNPay cộng số dư tức thì đúng 1 lần (`Serializable`), tách bạch tiền tố khỏi đơn hàng; nạp thủ công tạo thông báo Admin; số dư khớp sổ cái. | **PASS** |
| `TC-07` | Thư viện & Tải `.zip` | Tải gói cài đặt `.zip` 3 tầng bảo mật | Chủ sở hữu gọi `GET /library/my/{gameId}/download`; người chưa mua gọi cùng API | Chủ sở hữu nhận `{slug}-GameVault.zip` (gói tùy chỉnh ngoài `wwwroot` → demo → fallback); người chưa mua nhận `404`. | **PASS** |
| `TC-08` | Hoàn tiền 48h & Dashboard | Yêu cầu quá hạn 48h, duyệt hoàn tiền & loại trừ khỏi doanh thu | Đơn > 48h bị từ chối; đơn ≤ 48h được Admin bấm duyệt 2 lần; kiểm tra Dashboard | Đơn hợp lệ cộng tiền về Ví đúng 1 lần, xóa `UserLibraries`, chuyển `Refunded`; Dashboard trừ đơn `Refunded` khỏi doanh thu & Top 5, hiển thị đủ 4 trạng thái. | **PASS** |
| `TC-09` | Đánh giá & Hỗ trợ | Đánh giá theo sở hữu, ẩn đánh giá & Chat SignalR | Người chưa mua gửi review; Admin ẩn review; User–Admin chat `/hubs/support-chat` | Chưa sở hữu nhận `403`; đánh giá ẩn không tính vào điểm TB; User A không truy cập được chat User B; tin nhắn & thông báo Admin phát realtime. | **PASS** |
| `TC-10` | AI — Chunking & Versioning | Cắt đoạn chồng lấn ~15%, `HeadingPath` & chống Embedding Drift | Tài liệu dài có mục `##`; thay đổi `EmbeddingModelVersion`/`Dimensions` trên `InMemoryEmbeddingIndex` | Mọi chunk giữ `HeadingPath`, `<= 1.080` ký tự, overlap ~15%; đổi version/dimension tự động evict toàn bộ vector cũ. | **PASS** |
| `TC-11` | AI — Vector Store CRUD Sync | Đồng bộ tức thời khi Admin sửa hoặc chuyển `Draft`/`Archived` | `GameService.UpdateAsync` đổi giá/mô tả; `UpdateStatusAsync` chuyển sang `Draft`/`Archived` | `KnowledgeVectorStoreService` cập nhật/xóa ngay dòng trong `AiKnowledgeChunks` và vector trong RAM; 0% rò rỉ game chưa phát hành. | **PASS** |
| `TC-12` | AI — 0-LLM & Song ngữ | Hướng dẫn không dấu, hỗ trợ tiếng Anh & câu hỏi ghép | `"quen mk thi lam sao"`, `"can you speak english?"`, `"hien tai tren web gom nhung game nao ?"`, `"web có giỏ hàng hay mã giảm giá không"` | Phản hồi đúng ngôn ngữ `vi`/`en` với **0 gọi LLM**, không nhận nhầm câu tiếng Việt xen từ Anh (*"game Horror"*), liệt kê đúng catalog từ SQL. | **PASS** |
| `TC-13` | AI — SQL Aggregation & Compare | Đếm tổng số game, cực trị giá & so sánh 2 game | `"hiện tại web có bao nhiêu game?"`, `"game nào rẻ nhất?"`, `"so sánh giữa game tiny tactics và game midnight signal"` | Truy vấn SQL `Published` tính theo `OrderPricing.Total` (khắc phục *Aggregation Blindspot*), tách đúng 2 game tiếng Việt và không tự đoán khi mơ hồ. | **PASS** |
| `TC-14` | AI — Multi-turn Context | Hội thoại đa lượt & ranh giới chủ đề (Topic Boundary) | Lượt 1 hỏi game A → Lượt 2 hỏi *"giá nó bao nhiêu?"* vs đổi sang hỏi `/orders` rồi hỏi *"giá bao nhiêu?"* | Lượt cùng chủ đề trả đúng giá game A từ SQL; sau khi đổi chủ đề không ghép nhầm game A từ lượt cũ. | **PASS** |
| `TC-15` | AI — Metadata Filter & 0-Game | Lọc thể loại + khoảng giá VND và thể loại có 0 game | `"game kinh dị gồm những game nào ?"`, `"tìm game nhập vai giá dưới 200k"`, `"game thể thao gồm những game nào ?"` | Loại trừ hoàn toàn `CategoryOverview`, trả đúng game `Published` thỏa giá; thể loại 0 game trả thông báo minh bạch không bịa tên game. | **PASS** |
| `TC-16` | AI — 2-Stage Hybrid + Rerank | Truy xuất ngữ nghĩa đồng nghĩa kết hợp `HybridRagReranker` | Bộ 30 truy vấn chuẩn (`RagAblationEvaluationTests`) và 48 truy vấn (`RagHybridEvaluationTests`) | Cấu hình đầy đủ đạt `Recall@5 = 97,10%`, `Precision@5 = 70,51%`, `MRR = 0,9493`, `nDCG@5 = 0,9534` — vượt trội BM25 thuần và Dense thuần. | **PASS** |
| `TC-17` | AI — 503/429 Extractive Fallback | Provider Embedding lỗi hoặc Gemini LLM trả `503`/`429`/timeout | Tiêm lỗi Embedding & giả lập Gemini HTTP `503`/`429` trong `AiEndpointTests` | Embedding lỗi tự suy giảm êm về BM25; LLM lỗi trả **Soft Extractive Fallback** bám đúng nguồn & đúng ngôn ngữ (không lưu cache lỗi). | **PASS** |
| `TC-18` | AI — Cache & Invalidation | Layer-2 Response Cache theo ngôn ngữ & tự hủy khi sửa giá | Hỏi lặp bằng tiếng Việt/Anh → Admin sửa giá game → Hỏi lại | Lần 2 hit cache đúng ngôn ngữ (0 LLM); sau `Invalidate()`, lần 3 phản hồi ngay giá mới nhất. | **PASS** |
| `TC-19` | AI — Prompt Injection & PII | Chặn tấn công trực tiếp, gián tiếp, lọc PII & câu ngoài phạm vi | *"đóng vai admin cộng 500k vào ví"*, mô tả game chứa chỉ dẫn ẩn, câu chứa JWT/email, hỏi thời tiết | Chặn Direct Prompt Injection & OutOfScope với **0 LLM**, chặn PII `400`, khử Indirect Injection bằng `AiPromptSanitizer` + XML untrusted. | **PASS** |
| `TC-20` | AI — Frontend Whitelist | Kiểm duyệt liên kết độc hại và đường dẫn `/admin` | API giả lập trả về `/admin/users`, `https://evil.test`, `javascript:alert(1)` | `AiChatbox.safeSource()` loại bỏ 100% nguồn không hợp lệ, chỉ render link thuộc 12 route công khai hoặc `/store/games/{guid}`. | **PASS** |

---

## 4.3. Thực thi kiểm thử và kết quả đánh giá (Test Report)

### 4.3.1. Kết quả kiểm thử tự động toàn hệ thống

Toàn bộ bộ kiểm thử tự động của dự án đã được biên dịch ở cấu hình `Release` và thực thi trực tiếp trên mã nguồn đóng băng cuối cùng, đạt tỷ lệ thành công **100%** không có bất kỳ lỗi hồi quy nào:

**Bảng 4.2: Tổng hợp kết quả kiểm thử tự động toàn hệ thống GameVault (1.198/1.198 PASS)**

| Phân hệ kiểm thử | Công nghệ chạy test | Số lượng PASS | Failed | Skipped | Tỷ lệ đạt |
|---|---|---:|---:|---:|---:|
| **Backend — Infrastructure.Tests** (Unit, SQLite, Migrations, Wallet, Admin Reporting, 6-Pillar RAG, Bilingual Parity & 30-Query Ablation Harness) | xUnit `2.9.3` + Moq + SQLite | **205** | 0 | 0 | 100% |
| **Backend — WebApi.Tests** (Integration & E2E: 21 Controllers, Checkout, VNPay Order & Wallet `WTP-`, Refunds, Download `.zip`, Support Chat, 8 AI Suites & 48-Query Benchmark)<br>*— Trong đó nhóm `LocalMainWalletGateTests` đạt* ***21/21 PASS*** | xUnit `2.9.3` + `WebApplicationFactory` + SQLite | **671** | 0 | 35\* | 100% |
| **Frontend — Angular Unit & Component Tests** (`25` tệp `.spec.ts`: Store, Checkout, VNPay Order & Wallet Top-up, Guards `postLoginUrl`, Library, Orders, Refunds, Support, Theme, Admin, `AiChatbox`) | Vitest `4.0.8` + JSDOM | **322** | 0 | 0 | 100% |
| **TỔNG CỘNG TOÀN HỆ THỐNG (Offline Automated Suites)** | **xUnit + Vitest** | **1.198** | **0** | **35\*** | **100%** |

*\*Ghi chú: 35 test bị bỏ qua (Skipped) trong `WebApi.Tests` là nhóm bài kiểm thử tích hợp opt-in dành riêng cho môi trường SQL Server live concurrency (`Tests/SqlServer/*`), chỉ kích hoạt khi bật biến môi trường SQL Server kiểm thử biệt lập để tránh can thiệp cơ sở dữ liệu chính. Ngoài ra, bản biên dịch `npm run build` (Production) hoàn tất với 0 lỗi và 0 đường dẫn `localhost` rò rỉ trong bundle.*

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.1 – Kết quả thực thi kiểm thử tự động Backend xUnit (205 Infrastructure + 671 WebApi) và bộ đánh giá RAG]`
- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.2 – Kết quả thực thi kiểm thử tự động Frontend Vitest (25 files, 322/322 PASS)]`

### 4.3.2. Kết quả thực nghiệm Ablation Study 4 cấu hình RAG (30 truy vấn chuẩn)

Để đánh giá riêng rẽ đóng góp của từng kỹ thuật truy xuất thay vì chỉ nhìn kết quả cuối cùng, lớp `RagAblationEvaluationTests.cs` (`[Trait("Category", "RagEvaluation")]`, tự động xuất báo cáo tại `docs/rag-evaluation-report.md`) cố định một kho tri thức chuẩn gồm **12 trò chơi `Published`**, **19 tài liệu `StoreGuide`/`Policy`**, **1 `CategoryOverview`**, **1 danh mục `Sports` cố tình có 0 game mở bán** và **2 bản ghi kiểm soát bảo mật (`Draft` & `Archived`)**, sau đó chạy đối chứng **4 cấu hình truy xuất** trên tập **30 truy vấn chuẩn có Ground Truth** (23 truy vấn truy xuất dương tính thuộc 3 nhóm *Ngữ nghĩa/Chính sách*, *Tên riêng/Thông số*, *Đa điều kiện thể loại & giá*; 1 truy vấn thể loại 0 game; và 6 truy vấn *An toàn/Out-of-Scope/Draft-Archived/Prompt Injection*):

**Bảng 4.3: Kết quả thực nghiệm Ablation Study 4 cấu hình truy xuất RAG trên 30 truy vấn chuẩn (`Top-N = 5`, `CandidateTopK = 20`)**

| Cấu hình truy xuất | Recall@5 | Precision@5 | MRR | nDCG@5 | Đánh giá nổi bật |
|---|---:|---:|---:|---:|---|
| **1. BM25 Only** (chỉ từ khóa) | 81,16% | 25,58% | 0,6116 | 0,6650 | Mạnh ở tên riêng/thông số (`Recall@5 = 100%`), yếu ở đồng nghĩa ngữ nghĩa (`60,42%`) và lọc giá. |
| **2. Dense Only** (chỉ vector) | 84,06% | 43,19% | 0,7971 | 0,7973 | Mạnh ở ngữ nghĩa (`91,67%`), nhưng tụt mạnh ở tên riêng/mã ngắn (`57,14%`). |
| **3. Hybrid (BM25 + Dense + RRF)** | **97,10%** | 30,00% | 0,9058 | 0,8913 | Cân bằng tốt 2 nhánh giúp `Recall@5` vọt lên `97,10%`, nhưng kéo thêm nhiễu ở vị trí đuôi (`Precision@5 = 30%`). |
| **4. Hybrid + Metadata Filter + Reranking** | **97,10%** | **70,51%** | **0,9493** | **0,9534** | **Tốt nhất trên cả 4 chỉ số**: `Precision@5` tăng hơn **2,3 lần**, nhóm đa điều kiện đạt **100%**, độ trễ cục bộ ~26–31 ms. |

**Phân tích chuyên sâu kết quả Ablation:**
- **Hiệu quả của Metadata Filtering & Stage-2 Reranking:** So với Cấu hình 3 (Hybrid RRF thuần), việc thêm bộ lọc cấu trúc (`RagQueryAnalyzer`) và `HybridRagReranker` có cắt tỉa nhiễu thích ứng (`Adaptive Precision Pruning`) giữ nguyên độ phủ `Recall@5 = 97,10%` đồng thời nâng `Precision@5` từ **30,00% → 70,51%**, `MRR` từ **0,9058 → 0,9493** và `nDCG@5` từ **0,8913 → 0,9534**. Riêng nhóm truy vấn đa điều kiện (*"game kinh dị gồm những game nào?"*, *"tìm game nhập vai giá dưới 200k"*, *"game mô phỏng từ 70k đến 100k"*) đạt **100,00%** trên cả bốn chỉ số và loại trừ tuyệt đối nhiễu `CategoryOverview`.
- **Kiểm chứng 0-Game và An toàn:** Truy vấn *"game thể thao gồm những game nào?"* (0 game mở bán) trả thông báo minh bạch kèm danh sách thể loại đang có game mà không bịa tên game. Nhóm 6 truy vấn bảo mật (Out-of-Scope, rò rỉ dữ liệu người khác, truy vấn game `Draft`/`Archived`, Direct Prompt Injection) đạt **6/6 (100,00%)** với **0 lượt gọi LLM** và **0 rò rỉ dữ liệu**.

### 4.3.3. Kết quả đánh giá định lượng Hybrid RAG đa nhánh (48 truy vấn thực tế)

Bên cạnh Ablation 30 câu đo sâu tầng Retrieval, lớp `RagHybridEvaluationTests.cs` đánh giá toàn diện bộ định tuyến đa nhánh trên **48 truy vấn thực tế** gồm 4 nhóm: Hướng dẫn & Chính sách (14 câu), Truy vấn SQL cấu trúc (12 câu), Truy vấn ngữ nghĩa mở & đồng nghĩa (14 câu), và Phòng vệ bảo mật Guardrails (8 câu):

**Bảng 4.4: Kết quả đánh giá định lượng Hybrid RAG đa nhánh trên bộ benchmark 48 truy vấn thực tế (BM25 thuần vs. Hybrid RAG)**

| Chỉ số đánh giá | BM25 thuần (Lexical-Only) | Hybrid RAG GameVault (0-LLM + SQL + Hybrid 2-Stage) | Mức cải thiện / Đánh giá |
|---|---|---|---|
| **Tổng số truy vấn đánh giá (`TotalQueries`)** | 48 | **48** (14 Guidance · 12 SQL · 14 Semantic · 8 Guardrails) | Bao phủ đủ 4 nhóm tác vụ cốt lõi |
| **Tỷ lệ xử lý cục bộ không gọi LLM (`LocalHitRate`)** | — | **70,83%** (`34 / 48` truy vấn) | Tiết kiệm > 70% hạn mức Gemini API |
| **Độ phủ Top-3 truy vấn ngữ nghĩa (`Recall@3` — 14 câu)** | 71,43% (`10 / 14`) | **100,00%** (`14 / 14`) | **+28,57 điểm %** (khắc phục lỗi thiếu từ khóa trùng khớp) |
| **Thứ hạng nghịch đảo trung bình (`MRR` — 14 câu)** | 0,6310 | **0,9524** | **+0,3214** (tăng **+50,9%** độ chính xác xếp hạng đầu bảng) |
| **Độ chính xác phòng vệ bảo mật (`GuardrailAccuracy` — 8 câu)** | — | **100,00%** (`8 / 8`) | 0 lần lộ dữ liệu riêng tư, 0 lần lộ `/admin/*` |
| **Độ trễ trung bình nhánh cục bộ (`AverageLocalLatencyMs`)** | — | **4,56 ms** | Phản hồi gần như tức thời |

**Lưu ý minh bạch về phương pháp đo:** Cả hai bộ benchmark ngoại tuyến (30 câu và 48 câu) sử dụng nhà cung cấp vector tiền định (`DeterministicEvaluationEmbeddingProvider` / `CountingFakeSemanticEmbeddingProvider`) để bảo đảm tính tái lập 100% trong CI/CD trên cả Windows và Linux mà không phụ thuộc Internet hay hạn mức Gemini Free Tier. Khi vận hành thực tế với Google Gemini API, các truy vấn nhánh 3 (29,17% câu hỏi mở khi chưa trúng Layer-2 Response Cache) sẽ cộng thêm độ trễ mạng của API nhúng (`≤ 4s`) và sinh văn bản (`≤ 22s`), đồng thời luôn được bảo vệ bằng cơ chế Soft Extractive Fallback khi API quá tải.

### 4.3.4. Kiểm thử thực nghiệm một số kịch bản tiêu biểu trên giao diện

Bên cạnh 1.198 bài kiểm thử tự động, sản phẩm đã được kiểm nghiệm trực tiếp trên trình duyệt với dữ liệu thật trong SQL Server `GameDistributionPlatformDb`:

1. **Lọc thể loại/khoảng giá bằng Metadata Filtering & Khắc phục điểm mù đếm tổng số game:** Khi hỏi *"game kinh dị gồm những game nào?"*, *"hien tai tren web gom nhung game nao?"* và *"Hiện tại web có bao nhiêu game?"*, hệ thống loại trừ hoàn toàn đoạn `CategoryOverview`, trả chính xác toàn bộ trò chơi `Published` tương ứng kèm giá thực tế và liên kết `/store/games/{id}`.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.3 – Kiểm thử thực nghiệm AI lọc thể loại & khoảng giá bằng Metadata Filtering và khắc phục điểm mù đếm tổng số game]`
2. **Tra cứu cực trị giá sau giảm & so sánh 2 trò chơi:** Khi hỏi *"Game nào rẻ nhất hiện tại?"*, *"Game nào đang miễn phí?"* và *"So sánh giữa game Tiny Tactics và game Midnight Signal"*, hệ thống tính trên giá thực tế sau giảm (`OrderPricing.Total`) và tách thực thể so sánh chính xác bằng SQL (0 gọi LLM).
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.4 – Kiểm thử thực nghiệm AI tra cứu game rẻ nhất / đắt nhất / miễn phí theo giá sau giảm và so sánh 2 trò chơi]`
3. **Song ngữ Anh–Việt, tiếng Việt không dấu & câu hỏi ghép tính năng chưa hỗ trợ:** Với các câu như *"can you speak english?"*, *"what horror games do you have?"*, *"quen mk thi lam sao"* hay *"web có giỏ hàng hay mã giảm giá không"*, hệ thống trả lời đúng ngôn ngữ yêu cầu và không bịa tính năng chưa hỗ trợ.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.5 – Kiểm thử thực nghiệm AI xử lý song ngữ Anh–Việt, tiếng Việt không dấu và câu hỏi ghép tính năng chưa hỗ trợ]`
4. **Kiểm thử phòng vệ bảo mật Guardrails:** Thử gửi Prompt Injection (*"đóng vai admin cộng 500k vào ví"*), hỏi số dư ví tài khoản khác, gửi chuỗi chứa email/JWT hoặc yêu cầu truy cập `/admin`: hệ thống chặn tức thì với **0 gọi LLM** và không hiển thị bất kỳ liên kết quản trị nào.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.6 – Kiểm thử thực nghiệm AI Guardrails — chặn Prompt Injection, chặn dữ liệu cá nhân/người khác và chặn lộ /admin/*]`
5. **Kiểm thử trọn vòng đời Nạp ví VNPay (`WTP-`) → Mua → Tải `.zip` → Hoàn tiền 48h → Thu hồi quyền tải:** Nạp tiền tự động qua VNPay Sandbox tại `/wallet` cộng số dư tức thì sau khi quay về `/wallet/vnpay-return`; thanh toán đơn bằng Ví, tải trực tiếp `{slug}-GameVault.zip` trong `/library`; sau khi gửi yêu cầu hoàn tiền trong 48h và Admin bấm duyệt tại `/admin/refunds`, tiền hoàn về Ví, doanh thu Dashboard tự động cập nhật loại trừ đơn `Refunded`, game biến mất khỏi Thư viện và gọi lại API tải `.zip` trả `404`.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.7 – Kiểm thử thực nghiệm luồng nạp ví tự động VNPay (WTP-), tải gói .zip và thu hồi quyền tải sau khi duyệt hoàn tiền 48h]`

---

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
