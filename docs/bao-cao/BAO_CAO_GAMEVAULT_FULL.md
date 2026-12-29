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

Lời đầu tiên, em xin bày tỏ lòng biết ơn chân thành và sâu sắc nhất đến **`[Thầy/Cô + Học vị + Họ và tên Giảng viên hướng dẫn]`**, người đã tận tâm định hướng đề tài, theo sát tiến độ và đóng góp nhiều ý kiến chuyên môn sắc bén trong suốt quá trình em nghiên cứu, xây dựng sản phẩm và hoàn thiện báo cáo này. Những góp ý quý báu về kiến trúc phần mềm, kỹ thuật Hybrid RAG, đánh giá định lượng và chuẩn mực kiểm thử đã giúp em khắc phục nhiều hạn chế kỹ thuật và nâng cao đáng kể chất lượng sản phẩm thực tế.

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
    - 1.4.6. Công cụ hỗ trợ phát triển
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
    - 2.3.3. Kiến trúc Hybrid RAG đa nhánh của GameVault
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
  - 3.3. Triển khai hệ thống thử nghiệm
- **CHƯƠNG 4: KIỂM THỬ**
  - 4.1. Kế hoạch kiểm thử
    - 4.1.1. Mục đích kiểm thử
    - 4.1.2. Phạm vi kiểm thử
    - 4.1.3. Phương pháp kiểm thử
  - 4.2. Thiết kế test case tiêu biểu
  - 4.3. Thực thi kiểm thử và kết quả đánh giá (Test Report)
    - 4.3.1. Kết quả kiểm thử tự động toàn hệ thống
    - 4.3.2. Kết quả đánh giá định lượng Hybrid RAG (Offline Evaluation Suite — 48 truy vấn)
    - 4.3.3. Kiểm thử thực nghiệm một số kịch bản tiêu biểu trên giao diện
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
    - 5.4.2. Hoàn thiện nghiệp vụ & triển khai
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
- **Hình 2.5:** Biểu đồ hoạt động (Activity Diagram) luồng xử lý Trợ lý AI Hybrid RAG và lớp phòng vệ Guardrails (US-03 & US-04)
- **Hình 2.6:** Sơ đồ kiến trúc tổng quát hệ thống phân phối trò chơi trực tuyến GameVault
- **Hình 2.7:** Sơ đồ kiến trúc Hybrid RAG đa nhánh, Cache 2 tầng và cơ chế Auto-Invalidation của GameVault
- **Hình 2.8:** Lược đồ cơ sở dữ liệu quan hệ (ERD) của nền tảng GameVault trên SQL Server
- **Hình 3.1:** Cấu trúc giải pháp Backend theo Clean Architecture (`GameDistributionPlatform.sln`)
- **Hình 3.2:** Cấu trúc dự án Frontend Angular 21 (`frontend/src/app`)
- **Hình 3.3:** Giao diện tài liệu thử nghiệm API trên Swagger UI (`/swagger`)
- **Hình 4.1:** Kết quả thực thi kiểm thử tự động Backend xUnit và Offline RAG Benchmark 48 truy vấn
- **Hình 4.2:** Kết quả thực thi kiểm thử tự động Frontend Vitest (25 files, 312/312 PASS)
- **Hình 4.3:** Kiểm thử thực nghiệm AI khắc phục điểm mù đếm tổng số game (Aggregation Blindspot)
- **Hình 4.4:** Kiểm thử thực nghiệm AI tra cứu game rẻ nhất / đắt nhất / miễn phí theo giá sau giảm
- **Hình 4.5:** Kiểm thử thực nghiệm AI xử lý tiếng Việt không dấu, lỗi gõ và câu hỏi ghép tính năng chưa hỗ trợ
- **Hình 4.6:** Kiểm thử thực nghiệm AI Guardrails — chặn truy vấn dữ liệu cá nhân/người khác và chặn lộ `/admin/*`
- **Hình 4.7:** Kiểm thử thực nghiệm luồng tải gói `.zip` sau mua và tự động thu hồi quyền tải sau khi duyệt hoàn tiền 48h
- **Hình 5.1:** Giao diện Trang chủ GameVault ở chế độ Tối (Dark Mode) và chế độ Sáng (Light Mode)
- **Hình 5.2:** Giao diện Danh mục Cửa hàng (`/store/games`) với bộ lọc thể loại và khoảng giá sau giảm
- **Hình 5.3:** Giao diện Trang chi tiết trò chơi, cấu hình máy yêu cầu và đánh giá người chơi
- **Hình 5.4:** Giao diện Trang Thanh toán (`/checkout/:id/payment`) hỗ trợ chuyển đổi VNPay / Ví / Mô phỏng
- **Hình 5.5:** Giao diện Thư viện của tôi (`/library`) và tải trực tiếp gói cài đặt `.zip`
- **Hình 5.6:** Giao diện Lịch sử đơn hàng (`/orders`) và hộp thoại Gửi yêu cầu hoàn tiền trong 48 giờ
- **Hình 5.7:** Giao diện Ví của tôi (`/wallet`) hiển thị số dư, tạo yêu cầu nạp tiền và sổ cái giao dịch
- **Hình 5.8:** Giao diện Hồ sơ cá nhân (`/profile`) và Hỗ trợ trực tiếp realtime với Admin (`/support`)
- **Hình 5.9:** Giao diện Trợ lý AI GameVault (nút nổi, khung hội thoại, chip liên kết nguồn và nút Chat với Admin)
- **Hình 5.10:** Giao diện Dashboard Quản trị (`/admin`) với KPI 7/30 ngày và Top 5 trò chơi bán chạy
- **Hình 5.11:** Giao diện Quản lý trò chơi (`/admin/games`) và quản lý gói cài đặt `.zip`
- **Hình 5.12:** Giao diện Quản trị Đơn hàng, Hoàn tiền (`/admin/refunds`), Nạp tiền (`/admin/wallet/topups`) và Hỗ trợ (`/admin/support`)

---

# DANH MỤC BẢNG BIỂU

- **Bảng 1.1:** Tổng hợp các công nghệ, thư viện và dịch vụ sử dụng trong dự án GameVault
- **Bảng 2.1:** Danh sách các tác nhân (Actors) của hệ thống GameVault
- **Bảng 2.2:** User Story US-01 — Mua / Nhận game và Tải gói cài đặt `.zip` trực tiếp trong Thư viện
- **Bảng 2.3:** User Story US-02 — Yêu cầu và Xử lý Hoàn tiền trong 48 giờ
- **Bảng 2.4:** User Story US-03 — Tư vấn và Tra cứu dữ liệu chính xác qua Trợ lý AI Hybrid RAG
- **Bảng 2.5:** User Story US-04 — Phòng vệ bảo mật và Chống ảo giác trên Trợ lý AI (Guardrails)
- **Bảng 2.6:** Tổng hợp các yêu cầu phi chức năng trọng tâm của hệ thống GameVault
- **Bảng 2.7:** Cấu trúc bảng `AspNetUsers` (`ApplicationUser`)
- **Bảng 2.8:** Cấu trúc bảng `Categories`
- **Bảng 2.9:** Cấu trúc bảng `Games`
- **Bảng 2.10:** Cấu trúc bảng `Orders` và `OrderItems`
- **Bảng 2.11:** Cấu trúc bảng `Payments` và `UserLibraries`
- **Bảng 2.12:** Cấu trúc cụm Ví điện tử (`Wallets`, `WalletTopupRequests`, `WalletTransactions`, `WalletOperations`)
- **Bảng 2.13:** Cấu trúc bảng `RefundRequests`
- **Bảng 2.14:** Cấu trúc các bảng tương tác & kho tri thức AI (`GameReviews`, `UserWishlists`, `Notifications`, `SupportConversations`, `SupportMessages`, `PasswordResetOtps`, `AiKnowledgeChunks`)
- **Bảng 3.1:** Cấu hình môi trường chạy thử nghiệm cục bộ và thông số giới hạn AI
- **Bảng 4.1:** Bộ 18 kịch bản kiểm thử (Test Case) tiêu biểu cho GameVault và Trợ lý AI Hybrid RAG
- **Bảng 4.2:** Tổng hợp kết quả kiểm thử tự động toàn hệ thống GameVault (1.128/1.128 PASS)
- **Bảng 4.3:** Kết quả đánh giá định lượng Hybrid RAG trên bộ benchmark 48 truy vấn (BM25 thuần vs. Hybrid BM25 + Vector + RRF)

---

# BẢNG QUY ĐỔI CÁC TỪ VIẾT TẮT

| Từ viết tắt | Tiếng Anh đầy đủ | Nghĩa tiếng Việt |
|---|---|---|
| **AI** | Artificial Intelligence | Trí tuệ nhân tạo |
| **API** | Application Programming Interface | Giao diện lập trình ứng dụng |
| **BM25** | Best Matching 25 (Okapi BM25) | Thuật toán xếp hạng truy xuất thông tin theo từ khóa |
| **CORS** | Cross-Origin Resource Sharing | Cơ chế chia sẻ tài nguyên liên nguồn gốc |
| **CRUD** | Create, Read, Update, Delete | Các thao tác Tạo, Đọc, Cập nhật, Xóa dữ liệu |
| **DI** | Dependency Injection | Tiêm phụ thuộc |
| **DTO** | Data Transfer Object | Đối tượng truyền tải dữ liệu |
| **EF Core** | Entity Framework Core | Thư viện ánh xạ đối tượng – quan hệ cho .NET |
| **ERD** | Entity-Relationship Diagram | Lược đồ thực thể – mối kết hợp |
| **FOUC** | Flash of Unstyled Content | Hiện tượng nháy giao diện sai chủ đề khi tải trang |
| **HTTP / HTTPS** | Hypertext Transfer Protocol (Secure) | Giao thức truyền tải siêu văn bản (bảo mật) |
| **IDOR** | Insecure Direct Object Reference | Lỗ hổng tham chiếu đối tượng trực tiếp không an toàn |
| **JSON** | JavaScript Object Notation | Định dạng trao đổi dữ liệu dạng văn bản có cấu trúc |
| **JWT** | JSON Web Token | Chuẩn thẻ mã hóa xác thực không trạng thái |
| **KPI** | Key Performance Indicator | Chỉ số đo lường hiệu quả hoạt động |
| **LLM** | Large Language Model | Mô hình ngôn ngữ lớn |
| **MRR** | Mean Reciprocal Rank | Thứ hạng nghịch đảo trung bình |
| **NLP** | Natural Language Processing | Xử lý ngôn ngữ tự nhiên |
| **ORM** | Object-Relational Mapping | Ánh xạ đối tượng – quan hệ |
| **OTP** | One-Time Password | Mật khẩu xác thực dùng một lần |
| **PII** | Personally Identifiable Information | Thông tin định danh cá nhân nhạy cảm |
| **RAG** | Retrieval-Augmented Generation | Sinh văn bản tăng cường truy xuất tri thức |
| **RRF** | Reciprocal Rank Fusion | Hợp nhất thứ hạng nghịch đảo |
| **SPA** | Single-Page Application | Ứng dụng web đơn trang |
| **SQL** | Structured Query Language | Ngôn ngữ truy vấn có cấu trúc |
| **TTL** | Time To Live | Thời gian sống của dữ liệu trong bộ nhớ đệm |
| **UI / UX** | User Interface / User Experience | Giao diện người dùng / Trải nghiệm người dùng |
| **UML** | Unified Modeling Language | Ngôn ngữ mô hình hóa thống nhất |
| **UTC** | Coordinated Universal Time | Giờ phối hợp quốc tế |
| **VNPay** | Vietnam Payment | Cổng thanh toán trực tuyến VNPay |
| **XSS** | Cross-Site Scripting | Tấn công chèn mã kịch bản chéo trang |

---

# TÓM TẮT

Trong bối cảnh thị trường phân phối trò chơi số phát triển nhanh chóng, các nền tảng bán game trực tuyến không chỉ cần một quy trình mua sắm, thanh toán và tải gói cài đặt an toàn, khép kín mà còn cần một trợ lý thông minh có thể tư vấn trò chơi và giải đáp chính sách chính xác theo thời gian thực. Tuy nhiên, bộ lọc từ khóa truyền thống tỏ ra cứng nhắc trước ngôn ngữ tự nhiên giàu ngữ nghĩa, trong khi việc gọi trực tiếp Mô hình Ngôn ngữ Lớn (LLM) lại đối mặt với nguy cơ ảo giác thông tin, điểm mù đếm tổng hợp (*Aggregation Blindspot*), độ trễ cập nhật giá và chi phí hạn mức API.

Đề tài tập trung thiết kế và xây dựng hoàn chỉnh nền tảng phân phối trò chơi trực tuyến **GameVault** theo kiến trúc Clean Architecture trên **.NET 10 (ASP.NET Core Web API, EF Core 10, SignalR, Microsoft SQL Server)** và **Angular 21 (Standalone, Signals, Dark/Light Mode)**, đáp ứng 14 nhóm chức năng thực tế gồm: xác thực JWT kèm *Remember Me* & *Email OTP*, quản lý hồ sơ, cửa hàng lọc theo giá sau giảm, Wishlist, thanh toán đa phương thức linh hoạt (VNPay Sandbox, Ví điện tử kèm sổ cái bất biến, Mô phỏng, Miễn phí 0 ₫), hoàn tiền nguyên tử trong 48 giờ, tải trực tiếp gói `.zip` 3 tầng bảo mật ngoài `wwwroot`, đánh giá 1–5 sao có kiểm duyệt, thông báo, chat hỗ trợ realtime và cổng quản trị `/admin`.

Trọng tâm nghiên cứu là **Trợ lý AI Hybrid RAG đa nhánh** (`GameVault AI Assistant`): phân luồng xử lý cục bộ **0-LLM** cho hướng dẫn tính năng, tính năng chưa hỗ trợ, phòng vệ quyền riêng tư và câu hỏi ngoài phạm vi; truy vấn SQL thời gian thực (**0-LLM**) cho các bài toán đếm, cực trị giá, cấu hình và so sánh; kết hợp song song **Okapi BM25 ($k_1=1.5, b=0.75$)** và **Gemini Embedding (`gemini-embedding-001`) + Cosine Similarity** hợp nhất qua **Reciprocal Rank Fusion (RRF, $k=60$)** kèm suy giảm an toàn về BM25, Cache 2 tầng tự động hủy phiên bản và kiểm duyệt chống ảo giác từ máy chủ đến whitelist route trên giao diện. Kết quả kiểm thử đạt **1.128/1.128 bài kiểm thử tự động PASS (100%)** (Backend `165` Infrastructure + `651` WebApi, trong đó có `21/21` Wallet Gate; Frontend `312` Vitest). Trên bộ benchmark ngoại tuyến **48 truy vấn**, kiến trúc Hybrid RAG đạt `LocalHitRate = 70,83%` (34/48 câu với 0 LLM, độ trễ trung bình `13,79 ms`), `GuardrailAccuracy = 100,00%`, và nâng mạnh chất lượng truy xuất ngữ nghĩa so với BM25 thuần: `Recall@3` tăng từ **64,29%** lên **100,00%** và `MRR` tăng từ **0,5952** lên **0,8810**.

**Từ khóa:** GameVault, Phân phối trò chơi trực tuyến, Clean Architecture, Hybrid RAG, Okapi BM25, Reciprocal Rank Fusion (RRF), Google Gemini, Guardrails, ASP.NET Core 10, Angular 21.

---

# CHƯƠNG 1: TỔNG QUAN

## 1.1. Giới thiệu chung về đề tài

### 1.1.1. Lý do chọn đề tài

Trong những năm gần đây, ngành công nghiệp trò chơi điện tử (video games) chuyển dịch mạnh mẽ từ mô hình phân phối đĩa vật lý sang các nền tảng phân phối trò chơi số trực tuyến (Digital Game Distribution Platforms). Người chơi ngày nay kỳ vọng một trải nghiệm khép kín trên trình duyệt: từ khám phá danh mục trò chơi theo thể loại và mức giá sau khuyến mãi, xem cấu hình máy yêu cầu, thanh toán nhanh qua cổng nội địa hoặc ví điện tử, đến việc nhận quyền sở hữu và tải trực tiếp gói cài đặt về máy trong vài giây.

Song song với sự phát triển của các kho trò chơi số, bài toán **tìm kiếm và tư vấn trò chơi** ngày càng bộc lộ rõ những hạn chế của cơ chế lọc từ khóa truyền thống (Keyword/Filter-based Search). Người dùng phổ thông thường diễn đạt nhu cầu bằng ngôn ngữ tự nhiên giàu ngữ nghĩa hoặc tiếng Việt không dấu, ví dụ: *"game nhẹ cho máy cấu hình yếu"*, *"game thư giãn xả stress sau giờ làm"*, *"so sánh Echoes of Aether và Midnight Signal"*, hay *"hiện tại web có bao nhiêu game?"*. Bộ lọc danh mục cổ điển không thể hiểu ngữ nghĩa đồng nghĩa (synonym/paraphrase) cũng như không thể trả lời chính sách vận hành như điều kiện hoàn tiền trong 48 giờ hay cách tải game không cần mã kích hoạt.

Ở chiều ngược lại, việc tích hợp trực tiếp một Mô hình Ngôn ngữ Lớn (Large Language Model — LLM) theo kiểu "gọi API thuần" vào hệ thống phân phối sản phẩm lại dẫn tới nhiều rủi ro nghiêm trọng:

1. **Hiện tượng ảo giác thông tin (Hallucination):** LLM có thể tự bịa tên trò chơi không tồn tại, báo sai giá sau giảm, bịa chính sách hoàn tiền hoặc dẫn người dùng đến các tính năng hệ thống không hỗ trợ (như giỏ hàng nhiều món, nhập mã voucher, mua tặng bạn bè hay nhập CD Key).
2. **Điểm mù tổng hợp dữ liệu (Aggregation Blindspot):** Ngay cả với kiến trúc RAG truyền thống chỉ lấy Top-$K$ đoạn văn bản (ví dụ $K = 4$), LLM vẫn không thể đếm chính xác tổng số trò chơi đang phát hành trên cửa hàng, hay xác định chính xác trò chơi rẻ nhất/đắt nhất theo giá sau giảm thực tế.
3. **Độ trễ cập nhật dữ liệu và chi phí hạn mức (Quota/Latency):** Giá bán, phần trăm giảm giá và trạng thái phát hành (`Draft` / `Published` / `Archived`) thay đổi liên tục từ quản trị viên. Nếu không có cơ chế đối chiếu dữ liệu cấu trúc thời gian thực và phân luồng câu hỏi xử lý cục bộ (**0 LLM call**), hệ thống vừa dễ trả thông tin cũ vừa nhanh chóng cạn kiệt hạn mức gọi API (đặc biệt với gói miễn phí Gemini Free Tier).
4. **Rủi ro bảo mật và quyền riêng tư:** Nếu không có lớp kiểm duyệt đầu vào/đầu ra (Guardrails), chatbot có thể bị thao túng bằng Prompt Injection, để lộ đường dẫn quản trị (`/admin/*`) hoặc trả lời sai lệch về dữ liệu riêng tư của tài khoản khác.

Xuất phát từ các yêu cầu thực tiễn và thách thức kỹ thuật nêu trên, đề tài **"Xây dựng nền tảng phân phối game trực tuyến GameVault tích hợp Trợ lý AI Hybrid RAG"** được thực hiện nhằm xây dựng hoàn chỉnh một sản phẩm web phân phối game số theo kiến trúc Clean Architecture, đồng thời thiết kế và hiện thực hóa phân hệ Trợ lý AI Hybrid RAG đa nhánh có khả năng kết hợp xử lý cục bộ (0 LLM), truy vấn SQL thời gian thực, truy xuất lai **Okapi BM25 + Embedding Vector + Reciprocal Rank Fusion (RRF)** và hệ thống Guardrails chặt chẽ.

### 1.1.2. Mục tiêu nghiên cứu

**Mục tiêu tổng quát:**
Thiết kế, xây dựng và kiểm chứng hoàn chỉnh nền tảng phân phối trò chơi trực tuyến **GameVault** theo kiến trúc Clean Architecture (ASP.NET Core Web API .NET 10 + Angular 21 + Microsoft SQL Server), tích hợp **Trợ lý AI Hybrid RAG** có khả năng tư vấn trò chơi, tra cứu số liệu chính xác theo thời gian thực, giải đáp chính sách vận hành trung thực và phòng vệ an toàn trước các rủi ro ảo giác cũng như truy vấn không hợp lệ.

**Mục tiêu cụ thể:**
- Xây dựng đầy đủ **14 nhóm chức năng nghiệp vụ** của nền tảng GameVault cho cả Khách hàng và Quản trị viên: Xác thực JWT kèm *Ghi nhớ đăng nhập* & *Quên mật khẩu Email OTP*, Quản lý hồ sơ cá nhân, Cửa hàng & bộ lọc tính theo giá sau giảm, Danh sách yêu thích (Wishlist), Thanh toán đa phương thức linh hoạt (VNPay Sandbox, Ví của tôi, Thanh toán mô phỏng, Nhận miễn phí 0 ₫), Ví điện tử & sổ cái bất biến (Ledger), Lịch sử đơn hàng, Yêu cầu & duyệt hoàn tiền trong 48 giờ theo giao dịch nguyên tử, Thư viện & tải trực tiếp gói cài đặt `.zip` bảo mật 3 tầng, Đánh giá 1–5 sao theo sở hữu thật kèm kiểm duyệt, Hệ thống Thông báo, Chat hỗ trợ trực tiếp realtime qua SignalR, Chế độ giao diện Sáng/Tối (Dark/Light Mode) đồng bộ múi giờ Việt Nam (UTC+7), và Cổng quản trị `/admin` với Dashboard KPI 7/30 ngày.
- Thiết kế và triển khai **Trợ lý AI Hybrid RAG đa nhánh** (`GameVault AI Assistant`):
  - Tự động phân loại ý định song ngữ Việt/Anh (hỗ trợ cả tiếng Việt không dấu) để xử lý cục bộ với **0 lần gọi LLM** các nhóm hội thoại, hướng dẫn tính năng đã xác minh, tính năng chưa hỗ trợ, bảo vệ quyền riêng tư và từ chối câu hỏi ngoài phạm vi.
  - Truy vấn SQL trực tiếp (**0 LLM**) cho các câu hỏi cấu trúc và hội thoại đa lượt (đếm tổng số game/theo thể loại, game miễn phí, đang giảm giá, rẻ nhất/đắt nhất, cấu hình yêu cầu, so sánh 2 game) nhằm khắc phục hoàn toàn *Aggregation Blindspot*.
  - Kết hợp song song **Okapi BM25** ($k_1 = 1.5, b = 0.75$) và **Dense Embedding Vector** (`gemini-embedding-001`, lưu đệm trên `IMemoryCache` theo mã băm SHA-256 `ContentHash`, tính Cosine Similarity), hợp nhất thứ hạng bằng **Reciprocal Rank Fusion (RRF, $k = 60$)** kèm cơ chế suy giảm an toàn (Graceful Fallback) về BM25 khi mạng/API gián đoạn.
  - Áp dụng **Cache 2 tầng** (Document Snapshot Cache & RAG Response Cache) kết hợp tự động hủy cache (`AiKnowledgeCacheInvalidator`) tức thì khi Quản trị viên chỉnh sửa Game hoặc Category, cùng lớp kiểm duyệt đầu ra & whitelist route phía Frontend.
- Đánh giá chất lượng hệ thống bằng bộ kiểm thử tự động toàn diện (xUnit Backend + Vitest Frontend) và bộ đánh giá định lượng **Offline RAG Benchmark gồm 48 truy vấn thực tế** để đo lường sự cải thiện của Hybrid RAG so với tìm kiếm từ khóa BM25 thuần.

### 1.1.3. Phương pháp nghiên cứu

- **Phương pháp nghiên cứu lý thuyết:** Tổng hợp và phân tích tài liệu khoa học về Retrieval-Augmented Generation (Lewis et al., 2020), hàm xếp hạng từ khóa Okapi BM25 (Robertson & Zaragoza, 2009), kỹ thuật hợp nhất thứ hạng Reciprocal Rank Fusion — RRF (Cormack et al., 2009), kiến trúc Clean Architecture và tài liệu kỹ thuật chính thức của ASP.NET Core 10, Entity Framework Core 10, Angular 21, SignalR, Google Gemini API và cổng thanh toán VNPay.
- **Phương pháp phân tích và thiết kế hệ thống:** Sử dụng ngôn ngữ mô hình hóa thống nhất UML (Use Case Diagram, Activity Diagram) để đặc tả các luồng nghiệp vụ cốt lõi và luồng xử lý AI; thiết kế lược đồ cơ sở dữ liệu quan hệ chuẩn hóa trên Microsoft SQL Server với các ràng buộc toàn vẹn (`CheckConstraint`, `Unique Index`, `RowVersion`) bảo đảm tính nguyên tử giao dịch tài chính.
- **Phương pháp thực nghiệm phần mềm:** Hiện thực hóa hệ thống theo kiến trúc tách biệt Frontend–Backend (Decoupled SPA + RESTful API + WebSocket SignalR), áp dụng nguyên tắc Dependency Inversion để toàn bộ lõi AI và dịch vụ nghiệp vụ có thể kiểm thử tự động độc lập.
- **Phương pháp kiểm thử và đánh giá định lượng:** Kết hợp kiểm thử tự động mức đơn vị và tích hợp (xUnit + SQLite In-Memory + `WebApplicationFactory` ở Backend; Vitest + JSDOM ở Frontend), kiểm thử hộp đen thực tế trên trình duyệt, và thực thi bộ đánh giá định lượng **48 truy vấn** so sánh trực tiếp chỉ số `Recall@3`, `MRR`, `LocalHitRate`, `GuardrailAccuracy` và độ trễ trung bình.

### 1.1.4. Đối tượng và phạm vi nghiên cứu

- **Đối tượng nghiên cứu:**
  - Quy trình nghiệp vụ phân phối trò chơi số, quản trị giao dịch thanh toán/ví/hoàn tiền và bảo vệ tài nguyên tải xuống trên môi trường web.
  - Kiến trúc **Hybrid RAG đa nhánh** kết hợp bộ phân loại ý định cục bộ, truy xuất dữ liệu cấu trúc SQL, tìm kiếm lai Okapi BM25 + Embedding Vector + RRF và cơ chế Guardrails chống ảo giác/bảo mật.
- **Phạm vi nghiên cứu:**
  - **Phạm vi chức năng nền tảng:** Tập trung vào 14 phân hệ chức năng cốt lõi của GameVault phục vụ 3 nhóm tác nhân (*Khách vãng lai*, *Người dùng / Game thủ*, *Quản trị viên*). Hệ thống thực hiện mua trực tiếp từng trò chơi (chưa triển khai giỏ hàng đa món, mã giảm giá/voucher, tặng game cho bạn bè hay ứng dụng di động native).
  - **Phạm vi Trợ lý AI:** Hỗ trợ hỏi đáp tự nhiên bằng tiếng Việt và tiếng Anh **trong phạm vi dữ liệu công khai và tính năng hiện có của GameVault**. Trợ lý AI hoạt động trên endpoint công khai (`[AllowAnonymous]`), không truy cập dữ liệu tài khoản cá nhân hay dữ liệu quản trị nội bộ, và luôn từ chối lịch sự các truy vấn ngoài lĩnh vực GameVault.

---

## 1.2. Tổng quan về nền tảng phân phối trò chơi trực tuyến

### 1.2.1. Nghiệp vụ phân phối, thanh toán, sở hữu và tải game số

Khác với thương mại điện tử hàng hóa vật lý vốn phụ thuộc vào tồn kho và đơn vị vận chuyển, nền tảng phân phối trò chơi số quản lý tài sản kỹ thuật số với vòng đời nghiệp vụ đặc thù:

1. **Quản trị danh mục và xuất bản trò chơi:** Quản trị viên khởi tạo hồ sơ trò chơi ở trạng thái bản nháp (`Draft`), gắn thể loại (`Categories`), ảnh bìa/media, mô tả, cấu hình tối thiểu & đề nghị, giá bán VND, phần trăm giảm giá (`0–100%`) và tải lên gói cài đặt `.zip` (tối đa 50 MB). Chỉ khi chuyển sang trạng thái phát hành (`Published`), trò chơi mới hiển thị trên Cửa hàng và được đưa vào kho tri thức của Trợ lý AI; khi ngừng kinh doanh, trò chơi chuyển sang lưu trữ (`Archived`).
2. **Đặt hàng và thanh toán đa phương thức:** Giá thanh toán cuối cùng luôn được máy chủ tính thống nhất theo công thức làm tròn chuẩn `OrderPricing.Total(Price, DiscountPercent)` từ ảnh chụp giá tại thời điểm tạo đơn, tránh gian lận từ phía client. Với trò chơi 0 ₫, hệ thống hoàn tất *Nhận miễn phí* (Free Claim) tức thì. Với trò chơi trả phí, người dùng có thể chọn hoặc linh hoạt chuyển đổi giữa **VNPay Sandbox** (xác thực chữ ký `HMAC-SHA512`), **Ví của tôi** (trừ tiền nguyên tử gắn sổ cái bất biến) và **Thanh toán mô phỏng** trên các đơn đang chờ (`Pending`), trong khi đơn đã thanh toán (`Paid`) hoặc đã hoàn tiền (`Refunded`) bị khóa cứng chống thanh toán trùng.
3. **Cấp quyền sở hữu và tải gói cài đặt bảo mật:** Sau khi thanh toán thành công, hệ thống ghi nhận quyền sở hữu duy nhất theo cặp `(UserId, GameId)` trong `UserLibraries`. Người chơi truy cập **Thư viện của tôi** (`/library`) để tải trực tiếp gói `.zip` về máy thông qua API xác thực JWT và kiểm tra sở hữu thực tế — tệp `.zip` tùy chỉnh được lưu tách biệt ngoài thư mục công khai `wwwroot` (tại `App_Data/game-packages/`), ngăn chặn hoàn toàn việc chia sẻ link tải trái phép.

### 1.2.2. Nghiệp vụ tư vấn game, hoàn tiền và hỗ trợ người chơi

Để nâng cao tỷ lệ chuyển đổi và độ tin cậy của nền tảng, ba nghiệp vụ hậu mãi và tương tác người chơi giữ vai trò then chốt:

- **Tư vấn khám phá trò chơi:** Người chơi thường so sánh giá sau giảm giữa các tựa game, hỏi cấu hình máy có phù hợp với laptop cấu hình yếu hay tìm trò chơi theo cảm xúc/lối chơi. Trợ lý AI cần trả lời nhanh, bám sát dữ liệu thật trên cửa hàng và gắn liên kết điều hướng trực tiếp tới trang chi tiết trò chơi.
- **Chính sách hoàn tiền minh bạch (48 giờ):** GameVault cho phép người mua gửi yêu cầu hoàn tiền ngay tại *Lịch sử đơn hàng* trong vòng **2 ngày (48 giờ)** kể từ lúc mua (`Order.PaidAt ?? Order.CreatedAt`) đối với đơn hàng trả phí (`> 0 ₫`) còn sở hữu trong thư viện. Khi Quản trị viên duyệt, hệ thống thực hiện trọn gói trong một giao dịch cô lập (`Serializable`): cộng tiền về Ví của người dùng, ghi sổ cái `WalletTransactions`, gỡ quyền sở hữu khỏi `UserLibraries` (chặn tải lại gói `.zip`), chuyển trạng thái đơn sang `Refunded` và gửi thông báo tự động.
- **Đánh giá cộng đồng và hỗ trợ trực tiếp:** Chỉ người dùng thực sự sở hữu trò chơi mới được viết đánh giá 1–5 sao (tối đa 1 đánh giá/game), kèm cơ chế kiểm duyệt ẩn/khôi phục từ Quản trị viên. Khi gặp sự cố vượt quá phạm vi tự động hóa của AI, người chơi có thể bấm nút **"Chat với Admin"** ngay trên tiêu đề khung Trợ lý AI để kết nối phòng chat thời gian thực (SignalR) với Quản trị viên.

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
  - Chưa tích hợp trợ lý hội thoại AI hiểu ngôn ngữ tự nhiên tiếng Việt để tư vấn, so sánh giá sau giảm hay giải đáp chính sách ngay trên cửa hàng; hỗ trợ khách hàng chủ yếu qua hệ thống ticket bất đồng bộ.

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
  - Chưa tích hợp trợ lý AI Hybrid RAG có khả năng tự động giải đáp chính sách, so sánh giá thực tế và chuyển tiếp liền mạch sang nhân viên hỗ trợ.

### 1.3.4. Bài học đúc kết và cơ sở đề xuất yêu cầu cho GameVault

Từ phân tích ba nền tảng trên, đề tài kế thừa các điểm mạnh đã được kiểm chứng và khắc phục các khoảng trống thực tế để định hình bộ yêu cầu cho **GameVault**:

1. **Trải nghiệm Web khép kín, tải trực tiếp `.zip` không rườm rà:** Học hỏi tính tiện lợi từ GOG.com và Epic Games Store — người chơi mua hoặc nhận game miễn phí 0 ₫ rồi tải ngay gói `.zip` trong Thư viện mà không cần nhập License Key, đồng thời vẫn bảo mật tệp phía server ngoài `wwwroot`.
2. **Địa phương hóa tối đa cho người dùng Việt Nam:** Hỗ trợ giao diện 100% tiếng Việt, chuyển đổi **Dark/Light Mode** không nháy màn hình (Anti-FOUC), đồng bộ múi giờ Việt Nam (**UTC+7**), thanh toán qua **VNPay Sandbox** và **Ví VND nội bộ**, hoàn tiền 48 giờ trực tiếp về Ví.
3. **Tích hợp Trợ lý AI Hybrid RAG + Chat hỗ trợ Admin realtime:** Khắc phục hoàn toàn điểm yếu tìm kiếm từ khóa đơn thuần bằng mô hình lai **0-LLM Local/SQL + Okapi BM25 + Gemini Embedding + RRF**, đảm bảo số liệu giá/số lượng chính xác tuyệt đối và cho phép chuyển sang chat trực tiếp với Quản trị viên qua SignalR chỉ bằng một lần bấm.

---

## 1.4. Công nghệ sử dụng

### 1.4.1. Bảng tóm tắt các công nghệ sử dụng

**Bảng 1.1: Tổng hợp các công nghệ, thư viện và dịch vụ sử dụng trong dự án GameVault**

| Nhóm công nghệ | Công nghệ / Thư viện | Phiên bản thực tế | Vai trò chính trong dự án |
|---|---|---|---|
| **Frontend** | Angular (Standalone Components, Signals) | `^21.2.0` | Xây dựng ứng dụng SPA với lazy-loading route, ChangeDetection `OnPush` và quản lý trạng thái phản ứng |
| **Frontend** | TypeScript & RxJS | `~5.9.2` / `~7.8.0` | Kiểm tra kiểu tĩnh nghiêm ngặt và xử lý luồng HTTP, timeout, hủy request cũ |
| **Frontend** | `@microsoft/signalr` | `^11.0.0` | Kết nối WebSocket thời gian thực cho tính năng Chat hỗ trợ giữa Người dùng và Admin |
| **Frontend** | SCSS + CSS Custom Properties | Chuẩn Angular CLI `21.2.29` | Thiết kế giao diện Dark/Light Mode đồng bộ kèm script Anti-FOUC trong `index.html` |
| **Backend** | .NET / ASP.NET Core Web API | `.NET 10.0` (`net10.0`) | Nền tảng xây dựng hệ thống RESTful API theo kiến trúc Clean Architecture 4 tầng |
| **Backend** | ASP.NET Core Identity & EF Core SQL Server | `10.0.15` | Quản lý người dùng, phân quyền Role, ánh xạ ORM và Migrations |
| **Backend** | JWT Bearer & `System.IdentityModel.Tokens.Jwt` | `10.0.15` / `8.19.2` | Xác thực không trạng thái (Stateless Auth), hỗ trợ *Remember Me* (14 ngày) và chống IDOR qua claim `sub` |
| **Backend** | ASP.NET Core SignalR & Rate Limiting | Tích hợp `.NET 10.0` | Nhắn tin realtime `/hubs/support-chat` và giới hạn tần suất request theo IP cho Auth & AI |
| **Backend** | `Microsoft.AspNetCore.OpenApi` & Swashbuckle SwaggerUI | `10.0.15` / `9.0.6` | Sinh đặc tả OpenAPI và giao diện thử nghiệm API `/swagger` |
| **CSDL & Lưu trữ** | Microsoft SQL Server & `IMemoryCache` | SQL Server Local / `.NET 10` | Lưu trữ dữ liệu quan hệ 22 bảng và bộ nhớ đệm 2 tầng (Document Snapshot, Vector & Response Cache) |
| **CSDL & Lưu trữ** | `System.IO.Compression.ZipArchive` & Local Storage | Tích hợp `.NET 10` | Lưu gói `.zip` tùy chỉnh ngoài `wwwroot` (`App_Data/game-packages`) và đóng gói dự phòng in-memory |
| **Trí tuệ nhân tạo** | Google Gemini REST API — Google Gemini Flash-Lite (cấu hình qua `Gemini:ChatModel`, mặc định `gemini-2.5-flash-lite`) & `gemini-embedding-001` | `v1beta` | Sinh câu trả lời JSON Schema nghiêm ngặt và tạo vector nhúng 512 chiều chuẩn hóa L2 |
| **Trí tuệ nhân tạo** | Pure C# Okapi BM25, Cosine Similarity & RRF ($k=60$) | Tự triển khai (`Infrastructure/Ai`) | Truy xuất lai từ khóa + ngữ nghĩa, hợp nhất thứ hạng và suy giảm an toàn không phụ thuộc thư viện nặng |
| **Thanh toán & Email** | VNPay Sandbox Gateway & SMTP (`SmtpClient`) | VNPay `2.1.0` | Thanh toán ký số `HMAC-SHA512` và gửi mã Email OTP 6 số (có Console Fallback ở môi trường local) |
| **Kiểm thử** | xUnit, Moq, EF Core SQLite, `Mvc.Testing` | `2.9.3` / `4.20.72` / `10.0.15` | Kiểm thử tự động Unit & Integration Backend (SQLite In-Memory) và Offline RAG Benchmark |
| **Kiểm thử** | Vitest & JSDOM | `^4.0.8` / `^28.0.0` | Kiểm thử tự động toàn bộ Component, Service, Guard và AI Chatbox phía Frontend |

### 1.4.2. Chi tiết công nghệ Frontend

Phân hệ giao diện được phát triển trên **Angular 21.2.0** với kiến trúc hoàn toàn không sử dụng `NgModule` (Standalone Components), kết hợp **Angular Signals** (`signal`, `computed`, `effect`) và chiến lược `ChangeDetectionStrategy.OnPush` giúp tối ưu hiệu năng hiển thị. Toàn bộ các tuyến đường (`app.routes.ts`) sử dụng kỹ thuật nạp lười (`loadComponent`) tách mã thành các chunk độc lập cho từng phân hệ (Store, Checkout, Library, Orders, Wallet, Support, Admin). Hệ thống chuyển đổi giao diện Tối/Sáng (`ThemeService`) đồng bộ thuộc tính `data-theme` và `color-scheme` ngay trước khi Angular khởi chạy thông qua đoạn script chống nháy màn hình (Anti-FOUC) trong `index.html`. Kết nối nhắn tin hỗ trợ trực tiếp với Quản trị viên sử dụng thư viện chính thức `@microsoft/signalr 11.0.0`.

### 1.4.3. Chi tiết công nghệ Backend

Backend được xây dựng trên **.NET 10 (`net10.0`)** theo kiến trúc **Clean Architecture** phân tách rõ ràng thành 4 project: `Domain` (thực thể, enum, logic sinh mã không phụ thuộc hạ tầng), `Application` (DTO, Interface, Options, quy tắc tính giá `OrderPricing` và ngoại lệ miền), `Infrastructure` (EF Core `AppDbContext`, triển khai dịch vụ, thanh toán VNPay, lưu trữ `.zip`, SMTP và lõi AI Hybrid RAG) và `WebApi` (21 REST Controllers, `SupportChatHub`, `GlobalExceptionHandler` chuẩn RFC 9110 `ProblemDetails`, Rate Limiter và cấu hình DI). Hệ thống xác thực sử dụng **ASP.NET Core Identity** kết hợp **JWT Bearer** (`MapInboundClaims = false`, kiểm tra trạng thái `IsActive` trực tiếp trong sự kiện `OnTokenValidated`), đồng thời tích hợp cổng thanh toán **VNPay Sandbox 2.1.0** với thuật toán ký xác thực `HMAC-SHA512` sắp xếp tham số theo `StringComparer.Ordinal`, múi giờ `UTC+7` và bảo vệ chống cộng tiền trùng (idempotency).

### 1.4.4. Chi tiết Cơ sở dữ liệu & Lưu trữ

Hệ thống sử dụng **Microsoft SQL Server** làm cơ sở dữ liệu quan hệ duy nhất (quản lý lược đồ qua EF Core Code-First Migrations). Các thao tác tài chính nhạy cảm như duyệt nạp ví, thanh toán bằng ví và duyệt hoàn tiền 48 giờ được bảo vệ bằng mức cô lập `IsolationLevel.Serializable`, khóa lạc quan `RowVersion`, số thứ tự giao dịch `LastSequence` và bảng biên lai bất biến `WalletOperations` / `WalletTransactions`. Song song với SQL Server, bộ nhớ đệm trong tiến trình **`IMemoryCache`** được sử dụng cho hai mục tiêu của phân hệ AI: lưu ảnh chụp tài liệu + vector nhúng theo `(DocumentKey, ContentHash)` và lưu đệm câu trả lời RAG độc lập (TTL 5 phút). Đối với tệp cài đặt trò chơi, lớp `LocalGamePackageStorage` lưu các gói `.zip` do Quản trị viên tải lên tại `App_Data/game-packages/{gameId}.zip` nằm hoàn toàn ngoài thư mục công khai `wwwroot`, ngăn chặn truy cập tĩnh trực tiếp từ trình duyệt.

### 1.4.5. Chi tiết Trí tuệ nhân tạo (AI)

Khác với cách tiếp cận phụ thuộc các framework nặng bên thứ ba, toàn bộ phân hệ AI của GameVault được thiết kế gọn nhẹ, minh bạch và kiểm soát chặt chẽ trực tiếp bằng C#/.NET 10:
- **Bộ phân loại ý định 0-LLM (`AiIntentClassifier`):** Dùng `GeneratedRegex` biên dịch sẵn (source-generated) hỗ trợ song ngữ Việt–Anh và chuyển đổi tiếng Việt không dấu (`FoldVietnamese`), xử lý tức thì các nhóm hội thoại, hướng dẫn tính năng, thông báo tính năng chưa hỗ trợ, bảo vệ riêng tư và câu hỏi ngoài phạm vi.
- **Thuật toán tìm kiếm từ khóa Okapi BM25 (`Bm25Scorer`):** Cài đặt thuần C# với tham số chuẩn $k_1 = 1.5, b = 0.75$, biến thể IDF không âm kiểu Lucene, nhân đôi trọng số tiêu đề (`Title x2`) và tách từ song song cả dạng không dấu lẫn tín hiệu có dấu (`~token`) để giữ độ chính xác cho tiếng Việt.
- **Tìm kiếm ngữ nghĩa Dense Vector (`GeminiEmbeddingProvider` & `InMemoryEmbeddingIndex`):** Gọi endpoint `models/gemini-embedding-001:embedContent` (chiều vector mặc định 512, chuẩn hóa đơn vị L2) với giới hạn thời gian chặt (`4 giây`), lưu đệm vector theo `ContentHash` trên `IMemoryCache` và tính **Cosine Similarity** trực tiếp bằng C#. Nếu nhà cung cấp gặp lỗi mạng, timeout hoặc hết quota, nhánh vector trả về rỗng để hệ thống suy giảm êm mượt về BM25 mà không làm gián đoạn trải nghiệm người dùng.
- **Hợp nhất thứ hạng Reciprocal Rank Fusion (`RrfFusion`):** Kết hợp danh sách xếp hạng từ BM25 và Vector bằng công thức $RRF(d) = \frac{1}{k + r_{\text{BM25}}(d)} + \frac{1}{k + r_{\text{Vector}}(d)}$ với hằng số $k = 60$, giúp các tài liệu đồng thuận ở cả hai nhánh vươn lên vị trí đầu bảng.
- **Sinh câu trả lời ràng buộc Schema & Guardrails (`GeminiProvider`, `GroundedChatPrompt`, `RagChatService`):** Gọi mô hình **Google Gemini Flash-Lite** (cấu hình qua `Gemini:ChatModel`, mặc định `gemini-2.5-flash-lite`) qua endpoint `:generateContent` ép đầu ra theo JSON Schema nghiêm ngặt (`answer` + `sourceIds`), áp dụng hậu kiểm `IsUnsafeOutput` (cấm URL/HTML), xác minh tính mới `AreCurrentAsync()` với SQL và kiểm duyệt whitelist đường dẫn trên Frontend.

### 1.4.6. Công cụ hỗ trợ phát triển

Quá trình phát triển, gỡ lỗi và kiểm chứng sản phẩm sử dụng hệ công cụ chuẩn công nghiệp: **Visual Studio** (chạy và debug Backend theo profile `GameDistributionPlatform (Main)`), **Visual Studio Code** (phát triển Frontend Angular & TypeScript), **Git / GitHub** (quản lý phiên bản mã nguồn), **Swagger UI / OpenAPI** (kiểm thử tương tác các API REST), **SQL Server Management Studio** (kiểm tra lược đồ và dữ liệu `GameDistributionPlatformDb`), cùng bộ công cụ dòng lệnh `.NET CLI (dotnet build / dotnet test)` và **Angular CLI / Vitest** cho kiểm thử tự động liên tục.

---

# CHƯƠNG 2: ĐẶC TẢ YÊU CẦU VÀ PHÂN TÍCH - THIẾT KẾ HỆ THỐNG

## 2.1. Yêu cầu người dùng

### 2.1.1. Xác định tác nhân hệ thống

Hệ thống GameVault phục vụ ba nhóm tác nhân chính có phân cấp quyền hạn rõ ràng được thực thi chặt chẽ ở cả tầng giao diện (Angular Route Guards) và tầng máy chủ (ASP.NET Core JWT Authentication & Role-Based Authorization).

**Bảng 2.1: Danh sách các tác nhân (Actors) của hệ thống GameVault**

| STT | Tác nhân | Vai trò (Role) | Mô tả phạm vi tương tác |
|---|---|---|---|
| 1 | **Khách vãng lai (Guest)** | Chưa đăng nhập | Khám phá Trang chủ và Danh mục trò chơi công khai (`Published`), tìm kiếm/lọc theo thể loại và giá sau giảm, xem chi tiết trò chơi/cấu hình/đánh giá công khai, đổi chế độ Sáng/Tối, đăng ký tài khoản, đăng nhập, khôi phục mật khẩu bằng Email OTP và trò chuyện với Trợ lý AI GameVault. |
| 2 | **Người dùng / Game thủ (User)** | `User` | Kế thừa toàn bộ quyền của Khách vãng lai; quản lý Hồ sơ cá nhân (đổi tên hiển thị, đổi mật khẩu), lưu Danh sách yêu thích (Wishlist), tạo đơn và thanh toán (VNPay / Ví / Mô phỏng / Nhận miễn phí 0 ₫), quản lý Ví & gửi yêu cầu nạp tiền, xem Lịch sử đơn hàng, gửi yêu cầu hoàn tiền trong 48 giờ, mở Thư viện tải trực tiếp gói `.zip`, viết/sửa/xóa đánh giá game đã sở hữu, nhận Thông báo và chat trực tiếp realtime với Admin. |
| 3 | **Quản trị viên (Admin)** | `Admin` | Kế thừa các thao tác nền tảng và toàn quyền truy cập cổng quản trị `/admin`: xem Dashboard KPI 7/30 ngày & Top 5 game bán chạy, CRUD Trò chơi/Thể loại & upload/xóa gói `.zip` cài đặt, quản lý Đơn hàng, duyệt/từ chối Hoàn tiền 48h, duyệt/từ chối Yêu cầu nạp tiền Ví, quản lý tài khoản Người dùng (khóa/mở, phân quyền), kiểm duyệt ẩn/khôi phục Đánh giá, phản hồi Chat hỗ trợ realtime và kích hoạt Reindex tri thức AI. |

### 2.1.2. Mô tả yêu cầu người dùng

Các yêu cầu nghiệp vụ thực tế của sản phẩm được tổ chức thành hai khối chính:

**A. Khối 14 nhóm chức năng nền tảng phân phối trò chơi GameVault:**
1. **Xác thực & Phiên làm việc:** Đăng ký tài khoản mới (mật khẩu tối thiểu 8 ký tự gồm chữ hoa, chữ thường, chữ số, ký tự đặc biệt), đăng nhập với tùy chọn *Ghi nhớ đăng nhập* (JWT 14 ngày thay vì 60 phút), đăng xuất và chặn đăng nhập nếu tài khoản bị tạm khóa.
2. **Khôi phục mật khẩu qua Email OTP:** Gửi mã OTP 6 số (lưu dạng băm `OtpHash`, hiệu lực 10 phút) qua SMTP hoặc cơ chế Console Fallback ở môi trường cục bộ để đặt lại mật khẩu an toàn.
3. **Quản lý Hồ sơ cá nhân (`/profile`):** Xem thông tin tài khoản, đổi tên hiển thị (2–50 ký tự, cập nhật tức thì lên thanh điều hướng) và đổi mật khẩu khi đã đăng nhập mà vẫn giữ nguyên phiên hợp lệ.
4. **Cửa hàng & Bộ lọc thông minh (`/store`, `/store/games`, `/store/games/:id`):** Hiển thị trò chơi nổi bật, trò chơi mới đáng chú ý, tìm theo tên, lọc theo thể loại hoạt động, sắp xếp và lọc khoảng giá dựa trên **giá thực tế sau giảm**, xem mô tả, ảnh/video gallery và cấu hình máy tối thiểu/đề nghị.
5. **Danh sách yêu thích (`/wishlist`):** Thêm/bỏ yêu thích nhanh trên thẻ game và trang chi tiết, xem toàn bộ danh sách đã lưu để quay lại mua thuận tiện.
6. **Đặt hàng & Thanh toán đa phương thức (`/checkout/:id`):** Hỗ trợ nhận miễn phí 0 ₫ (Free Claim), VNPay Sandbox (`HMAC-SHA512`), Ví của tôi và Thanh toán mô phỏng; cho phép chuyển đổi phương thức linh hoạt trên đơn đang `Pending` và chặn thanh toán trùng trên đơn đã `Paid`/`Refunded`.
7. **Ví điện tử & Sổ cái bất biến (`/wallet`):** Hiển thị số dư Ví VND ngay trên thanh điều hướng, tạo yêu cầu nạp tiền chờ duyệt, ghi nhận lịch sử giao dịch (nạp tiền, mua game, hoàn tiền) với số dư trước/sau chặt chẽ.
8. **Lịch sử đơn hàng (`/orders`):** Tra cứu toàn bộ đơn hàng của chính mình (chống IDOR), lọc theo trạng thái (`Pending`, `Paid`, `Cancelled`, `Refunded`), tiếp tục thanh toán đơn chờ.
9. **Hoàn tiền & Trả lại game trong 48 giờ (`/orders`, `/admin/refunds`):** Gửi yêu cầu hoàn tiền kèm lý do (10–500 ký tự) cho đơn trả phí còn trong 48 giờ và còn sở hữu; khi Admin duyệt sẽ hoàn tiền về Ví và thu hồi game khỏi Thư viện trong một giao dịch nguyên tử.
10. **Thư viện & Tải trực tiếp gói `.zip` (`/library`, `/library/:gameId`):** Quản lý game đã sở hữu và tải trực tiếp gói cài đặt `.zip` không cần nhập License Key theo cơ chế dự phòng 3 tầng bảo mật.
11. **Đánh giá trò chơi & Kiểm duyệt:** Người sở hữu game viết/sửa/xóa đánh giá 1–5 sao (tối đa 1 đánh giá/game, bình luận ≤ 1.000 ký tự); Admin có quyền ẩn/khôi phục đánh giá vi phạm (đánh giá ẩn tự động loại khỏi điểm trung bình).
12. **Hệ thống Thông báo (`/notifications`):** Thông báo tự động khi mua/nhận game thành công hoặc có kết quả duyệt hoàn tiền, hiển thị số lượng chưa đọc trên chuông điều hướng và đánh dấu đã đọc.
13. **Hỗ trợ trực tiếp realtime (`/support`, `/admin/support`):** Kênh chat hai chiều theo thời gian thực qua SignalR WebSocket giữa Người dùng và Quản trị viên, quản lý trạng thái hội thoại (`Open` / `Resolved`) và số tin chưa đọc.
14. **Giao diện Sáng/Tối & Cổng Quản trị (`/admin`):** Chuyển đổi mượt Dark/Light Mode không nháy màn hình, đồng bộ múi giờ Việt Nam (`UTC+7`), và bộ điều khiển Quản trị có huy hiệu đếm mục chờ xử lý (nạp tiền, hoàn tiền, hỗ trợ) cùng Dashboard KPI 7/30 ngày & Top 5 bán chạy.

**B. Khối chức năng phân hệ Trợ lý AI Hybrid RAG (`GameVault AI Assistant`):**
- Giao tiếp tự nhiên song ngữ Việt/Anh (chịu lỗi gõ không dấu), giải đáp trung thực 19+ chủ đề hướng dẫn tính năng hiện có và nêu rõ các tính năng hệ thống chưa hỗ trợ (giỏ hàng đa món, mã voucher, tặng game, License Key).
- Truy vấn chính xác dữ liệu cấu trúc từ SQL (tổng số game, số game theo thể loại, miễn phí, giảm giá, rẻ nhất/đắt nhất, giá cụ thể, cấu hình máy, so sánh 2 game) và ghi nhớ ngữ cảnh hội thoại đa lượt tối đa 4 lượt gần nhất có ranh giới chủ đề.
- Tư vấn khám phá trò chơi theo câu hỏi mở/ngữ nghĩa bằng kiến trúc **Hybrid Retrieval (BM25 + Embedding Vector + RRF)**, trả về câu trả lời có dẫn nguồn xác thực kèm liên kết nội bộ an toàn và nút chuyển tiếp nhanh **Chat với Admin**.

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
| **Mô tả** | Với tư cách là người chơi, tôi muốn mua hoặc nhận game miễn phí một cách linh hoạt (có thể đổi giữa VNPay, Ví và Mô phỏng khi đơn còn chờ) rồi tải trực tiếp tệp `.zip` trong Thư viện mà không cần nhập License Key. |
| **Tiêu chí chấp nhận (AC)** | 1. Chỉ cho phép tạo đơn cho game đang `Published` và người dùng chưa sở hữu.<br>2. Giá đơn hàng tính từ `OrderPricing.Total(Price, DiscountPercent)` trên máy chủ; game 0 ₫ cấp quyền ngay vào `UserLibraries`.<br>3. Đơn `Pending` cho phép đổi phương thức thanh toán (tự động chuyển lượt `Pending` cũ sang `Failed`, tăng `AttemptNumber`); đơn `Paid`/`Refunded` bị chặn thanh toán lại.<br>4. API tải game xác minh quyền sở hữu trong `UserLibraries` theo JWT `sub`, ưu tiên trả gói `.zip` tùy chỉnh ngoài `wwwroot` (≤ 50 MB) → gói demo (≤ 8 MB) → gói dự phòng sinh động in-memory chứa `README.txt` & `game-manifest.json`. |

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/activity_us01_mua_tai_game.puml]`
  *Hình 2.3: Biểu đồ hoạt động (Activity Diagram) luồng Mua / Nhận game và Tải gói cài đặt `.zip` (US-01)*

**Bảng 2.3: User Story US-02 — Yêu cầu và Xử lý Hoàn tiền trong 48 giờ**

| Hạng mục | Nội dung đặc tả |
|---|---|
| **Mã & Tên** | `US-02`: Yêu cầu hoàn tiền và duyệt hoàn tiền nguyên tử trong 48 giờ |
| **Tác nhân** | Người dùng (`User`) và Quản trị viên (`Admin`) |
| **Mô tả** | Với tư cách là người mua, tôi muốn gửi yêu cầu hoàn tiền cho đơn hàng trả phí trong vòng 2 ngày (48 giờ) kể từ lúc mua; khi Quản trị viên duyệt, tiền được hoàn tự động về Ví và game được gỡ khỏi Thư viện. |
| **Tiêu chí chấp nhận (AC)** | 1. Từ chối nếu quá 48 giờ (`UtcNow - purchaseTime > 2 ngày`), đơn không ở trạng thái `Paid`, tổng tiền `<= 0 ₫`, không còn sở hữu game, hoặc đã có yêu cầu `Pending`/`Approved`.<br>2. Khi Admin duyệt, thực hiện trọn gói trong giao dịch `IsolationLevel.Serializable`: cộng số dư vào Ví VND (`IWalletBalanceWriter`), ghi `WalletOperation` & `WalletTransaction`, xóa bản ghi `UserLibraries` (chặn tải `.zip`), đổi trạng thái đơn sang `Refunded` và tạo thông báo.<br>3. Bấm duyệt lặp lại đảm bảo tính lũy đẳng (idempotent), tuyệt đối không cộng tiền hai lần. |

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/activity_us02_hoan_tien.puml]`
  *Hình 2.4: Biểu đồ hoạt động (Activity Diagram) luồng Yêu cầu & Xử lý Hoàn tiền 48 giờ (US-02)*

**Bảng 2.4: User Story US-03 — Tư vấn và Tra cứu dữ liệu chính xác qua Trợ lý AI Hybrid RAG**

| Hạng mục | Nội dung đặc tả |
|---|---|
| **Mã & Tên** | `US-03`: Tư vấn khám phá game và tra cứu dữ liệu thực bằng Trợ lý AI Hybrid RAG |
| **Tác nhân** | Khách vãng lai / Người dùng |
| **Mô tả** | Với tư cách là người dùng trên Cửa hàng, tôi muốn đặt câu hỏi tự nhiên (có dấu hoặc không dấu) về giá, số lượng game, cấu hình, so sánh 2 game hoặc gợi ý theo sở thích để nhận câu trả lời chính xác kèm đường dẫn tới đúng trang game/hướng dẫn. |
| **Tiêu chí chấp nhận (AC)** | 1. Các câu hỏi hướng dẫn tính năng, tính năng chưa hỗ trợ, đếm số lượng game, game miễn phí/giảm giá/rẻ nhất/đắt nhất, tra cấu hình và so sánh 2 game được xử lý bằng **0 lần gọi LLM** từ bộ phân loại cục bộ hoặc SQL Live.<br>2. Câu hỏi ngữ nghĩa mở truy xuất song song **Okapi BM25** và **Gemini Embedding (Cosine ≥ 0.35)**, hợp nhất bằng **RRF ($k=60$)**; tự động suy giảm êm mượt về BM25 nếu Embedding gặp lỗi/timeout.<br>3. Khi Admin sửa giá/trạng thái Game hoặc Category, cache tri thức tự hủy tức thì qua `AiKnowledgeCacheInvalidator`; trước khi trả lời LLM còn đối chiếu lại `AreCurrentAsync()` với SQL. |

**Bảng 2.5: User Story US-04 — Phòng vệ bảo mật và Chống ảo giác trên Trợ lý AI (Guardrails)**

| Hạng mục | Nội dung đặc tả |
|---|---|
| **Mã & Tên** | `US-04`: Phòng vệ quyền riêng tư, chống Prompt Injection và kiểm duyệt liên kết |
| **Tác nhân** | Khách vãng lai / Người dùng & Hệ thống |
| **Mô tả** | Với tư cách là đơn vị vận hành nền tảng, hệ thống phải ngăn Trợ lý AI tiết lộ dữ liệu cá nhân, từ chối câu hỏi ngoài phạm vi GameVault, chống bịa đường dẫn và không bao giờ hiển thị liên kết quản trị `/admin/*`. |
| **Tiêu chí chấp nhận (AC)** | 1. Chặn ngay `400 ai_private_message` nếu câu hỏi hoặc `History` chứa email, JWT (`eyJ...`), khóa API (`AIza...`, `sk-...`) hoặc mật khẩu.<br>2. Xử lý cục bộ 5 nhóm truy vấn riêng tư (`Privacy*`) và từ chối lịch sự câu hỏi ngoài phạm vi (`OutOfScope`) với **0 LLM call**.<br>3. Hậu kiểm `RagChatService.IsUnsafeOutput()` chặn URL/HTML trong câu trả lời LLM; Frontend `AiChatbox.safeSource()` lọc chặt whitelist 12 route công khai (`guideRoutes`) và regex UUID `/store/games/{guid}`, loại bỏ tuyệt đối mọi đường dẫn `/admin/*` hoặc link ngoài. |

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/activity_ai_rag.puml]`
  *Hình 2.5: Biểu đồ hoạt động (Activity Diagram) luồng xử lý Trợ lý AI Hybrid RAG và lớp phòng vệ Guardrails (US-03 & US-04)*

### 2.2.2. Yêu cầu phi chức năng

**Bảng 2.6: Tổng hợp các yêu cầu phi chức năng trọng tâm của hệ thống GameVault**

| Tiêu chí | Yêu cầu kỹ thuật cụ thể | Cơ chế hiện thực trong GameVault |
|---|---|---|
| **1. Bảo mật & Chống IDOR** | Mọi thao tác cá nhân phải định danh từ JWT, không tin ID từ client; mật khẩu băm an toàn; chặn brute-force & lộ tệp cài đặt. | Đọc `UserId` duy nhất từ JWT claim `sub`; xác minh `IsActive` trong `OnTokenValidated`; OTP lưu dạng băm `OtpHash`; gói `.zip` nằm ngoài `wwwroot` kiểm tra `ReparsePoint`; Rate Limiting theo IP cho Auth & AI; `GlobalExceptionHandler` không trả stack trace. |
| **2. Hiệu năng & Caching** | Phản hồi tức thì cho câu hỏi phổ biến và tối ưu chi phí gọi API AI; truy vấn CSDL nhẹ, phân trang đầy đủ. | Luồng 0-LLM đạt độ trễ trung bình ~13,8 ms; Cache 2 tầng trên `IMemoryCache` (Document Snapshot 10 phút + Vector Cache 30 phút/2 giờ + Response Cache 5 phút) kèm tự hủy phiên bản tức thì; mọi truy vấn đọc dùng `AsNoTracking()`. |
| **3. Độ tin cậy & Graceful Fallback** | Hệ thống vận hành ổn định ngay cả khi dịch vụ ngoài (Gemini API, SMTP) chậm hoặc lỗi; giao dịch tiền tệ nhất quán tuyệt đối. | Giới hạn thời gian chặt từng chặng (`4s` embed hybrid, `22s` generate, `38s` tổng RAG, `42s` Frontend); `GeminiRequestGate` cooldown chống đốt quota; suy giảm an toàn về BM25 khi Embedding lỗi; giao dịch `Serializable` + idempotency cho Ví và Hoàn tiền. |
| **4. Khả năng mở rộng & Bảo trì** | Kiến trúc phân tách rõ nghiệp vụ và hạ tầng, dễ thay đổi nhà cung cấp LLM, Vector Store hoặc cổng thanh toán. | Clean Architecture 4 tầng với Dependency Inversion (`IRagChatService`, `IKnowledgeRetrievalService`, `ITextEmbeddingProvider`, `IGamePackageStorage`, `IWalletBalanceWriter`); hơn 1.100 bài kiểm thử tự động làm lưới an toàn khi tái cấu trúc. |
| **5. Trải nghiệm người dùng (UI/UX)** | Giao diện tiếng Việt đồng bộ, hỗ trợ chế độ Tối/Sáng mượt mà, chuẩn thời gian Việt Nam và tương thích đa thiết bị. | Hệ thống biến CSS ngữ nghĩa Dark/Light Mode + script Anti-FOUC trong `index.html`; chuẩn hóa toàn bộ mốc giờ hiển thị sang `UTC+7`; phản hồi trạng thái rõ ràng cho từng mã lỗi API. |

---

## 2.3. Kiến trúc hệ thống

### 2.3.1. Kiến trúc tổng quát hệ thống

GameVault được thiết kế theo mô hình **Client–Server phân tách hoàn toàn (Decoupled SPA + RESTful API + SignalR WebSocket)**, trong đó phần Backend tuân thủ chặt chẽ **Clean Architecture 4 tầng** nhằm bảo đảm quy tắc phụ thuộc hướng tâm (Dependency Rule):

- **Tầng trình diễn — Frontend (`Angular 21`):** Tổ chức theo cấu trúc `core/` (Auth, Interceptor gắn Bearer JWT, Models, Stores phản ứng bằng Signals) và `features/` (11 phân hệ giao diện tách biệt nạp lười: `store`, `checkout`, `library`, `orders`, `wallet`, `wishlist`, `notifications`, `profile`, `support`, `ai`, `admin`). Giao tiếp với Backend qua HTTPS REST API (`/api/v1/*`) và kênh WebSocket SignalR (`/hubs/support-chat`).
- **Tầng WebApi (`GameDistributionPlatform.WebApi`):** Đóng vai trò Composition Root (`Program.cs`, `AiRegistration.cs`), chứa 21 Controller REST, `SupportChatHub`, lớp xử lý ngoại lệ tập trung `GlobalExceptionHandler`, chính sách Rate Limiting và các cổng kiểm tra môi trường (`WalletFeatureGate`, `HealthEndpoints`).
- **Tầng Application (`GameDistributionPlatform.Application`):** Chứa các hợp đồng giao tiếp (DTOs, Service Interfaces), quy tắc tính giá tập trung `OrderPricing`, cấu hình xác thực `AiOptions`/`WalletOptions` và hệ thống ngoại lệ nghiệp vụ. Tầng này chỉ phụ thuộc vào `Domain`.
- **Tầng Domain (`GameDistributionPlatform.Domain`):** Định nghĩa 21 thực thể cốt lõi (`Game`, `Order`, `Payment`, `Wallet`, `RefundRequest`, `UserLibrary`, `AiKnowledgeChunk`...) và 9 kiểu liệt kê (Enums), hoàn toàn không phụ thuộc EF Core hay thư viện hạ tầng.
- **Tầng Infrastructure (`GameDistributionPlatform.Infrastructure`):** Cài đặt cụ thể `AppDbContext` (SQL Server), dịch vụ nghiệp vụ, tích hợp cổng **VNPay Sandbox**, gửi email **SMTP** (có Console Fallback), quản lý tệp `.zip` cục bộ (`LocalGamePackageStorage`), và toàn bộ **Lõi AI Hybrid RAG** tích hợp **Google Gemini API**.

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/kien_truc_tong_quat.mmd]`
  *Hình 2.6: Sơ đồ kiến trúc tổng quát hệ thống phân phối trò chơi trực tuyến GameVault*

### 2.3.2. Nguyên lý hoạt động công nghệ RAG (Retrieval-Augmented Generation)

**Retrieval-Augmented Generation (RAG)** (Lewis et al., 2020) là kiến trúc kết hợp sức mạnh suy luận/diễn đạt ngôn ngữ tự nhiên của Mô hình Ngôn ngữ Lớn (LLM) với một cơ chế truy xuất tri thức ngoài theo thời gian thực. Quy trình RAG kinh điển gồm ba pha nối tiếp **R → A → G**:

1. **Retrieval (Truy xuất):** Khi nhận câu hỏi $q$, hệ thống không gửi thẳng cho LLM trả lời bằng trí nhớ huấn luyện sẵn, mà truy vấn kho tri thức nội bộ để tìm tập đoạn tài liệu liên quan nhất $D_K = \{d_1, d_2, \dots, d_K\}$. Trong tìm kiếm hiện đại, việc chỉ dựa vào từ khóa (Lexical Search) dễ bỏ sót câu hỏi đồng nghĩa, trong khi chỉ dựa vào vector ngữ nghĩa (Dense Retrieval) lại kém nhạy với tên riêng hoặc mã thuật ngữ chính xác (như *VNPay*, *OTP*, *Echoes of Aether*). Do đó, **Hybrid Retrieval** kết hợp cả hai phương pháp và hợp nhất thứ hạng mang lại độ chính xác vượt trội.
2. **Augmentation (Bổ sung ngữ cảnh):** Tập đoạn tài liệu $D_K$ được lọc độ dài, đính kèm siêu dữ liệu xác thực và đóng gói vào khung prompt có cấu trúc cùng các chỉ thị hệ thống (System Instructions) quy định rõ phạm vi trả lời và quy tắc trích dẫn nguồn.
3. **Generation (Sinh câu trả lời):** LLM sinh câu trả lời chỉ dựa trên ngữ cảnh được cung cấp, giúp triệt tiêu hiện tượng ảo giác thông tin và cho phép cập nhật dữ liệu mới (như thay đổi giá game) mà không cần huấn luyện lại (fine-tune) mô hình.

Trong GameVault, ba thuật toán nền tảng của pha truy xuất lai được cài đặt trực tiếp bằng C# chuẩn hóa như sau:

- **Chấm điểm từ khóa Okapi BM25 (`Bm25Scorer`):** Với mỗi tài liệu $d$ có độ dài chuẩn hóa $|d|$ (trong đó token ở tiêu đề được nhân trọng số $\times 2$) và độ dài trung bình tập tài liệu $\text{avgdl}$:

$$\text{BM25}(q, d) = \sum_{t \in q} w_t \cdot \text{IDF}(t) \cdot \frac{f(t, d) \cdot (k_1 + 1)}{f(t, d) + k_1 \cdot \left(1 - b + b \cdot \frac{|d|}{\text{avgdl}}\right)}$$

  trong đó $k_1 = 1.5$, $b = 0.75$, biến thể IDF không âm kiểu Lucene $\text{IDF}(t) = \ln\!\left(1 + \frac{N - \text{df}(t) + 0.5}{\text{df}(t) + 0.5}\right)$, và trọng số $w_t = 1.0$ cho token không dấu kèm $w_t = 0.35$ cho token giữ nguyên dấu tiếng Việt (`~token`) nhằm vừa chịu lỗi gõ không dấu vừa giữ độ sắc nét về ngữ nghĩa.

- **Độ tương đồng Cosine cho tìm kiếm vector (`KnowledgeVectors.Cosine`):** Với vector truy vấn $\vec{u}$ và vector tài liệu $\vec{v}$ cùng số chiều $m$:

$$\text{Cosine}(\vec{u}, \vec{v}) = \frac{\sum_{i=1}^{m} u_i v_i}{\sqrt{\sum_{i=1}^{m} u_i^2} \cdot \sqrt{\sum_{i=1}^{m} v_i^2}}$$

- **Hợp nhất thứ hạng Reciprocal Rank Fusion (`RrfFusion`):** Hợp nhất danh sách xếp hạng không cùng thang đo giữa nhánh BM25 ($r_{\text{BM25}}$) và nhánh Vector ($r_{\text{Vector}}$) bằng hằng số làm mượt $k = 60$:

$$\text{RRF}(d) = \frac{1}{k + r_{\text{BM25}}(d)} + \frac{1}{k + r_{\text{Vector}}(d)}$$

  Tài liệu xuất hiện đồng thuận ở cả hai nhánh sẽ nhận tổng điểm gần gấp đôi so với tài liệu chỉ xuất hiện ở một nhánh, tự động đẩy kết quả đáng tin cậy nhất lên Top-$K$.

### 2.3.3. Kiến trúc Hybrid RAG đa nhánh của GameVault

Nhằm giải quyết đồng thời bốn yêu cầu khắt khe — **chính xác tuyệt đối về số liệu**, **hiểu ngữ nghĩa câu hỏi mở**, **tiết kiệm hạn mức Gemini Free Tier** và **chống ảo giác/bảo mật** — GameVault không chỉ cài đặt một đường ống RAG đơn tuyến mà xây dựng **Kiến trúc Hybrid RAG đa nhánh gồm 2 đường ống phối hợp**:

#### A. Đường ống đồng bộ tri thức & Tự động hủy Cache (Knowledge Synchronization & Auto-Invalidation)
- **Nguồn tri thức chuẩn (`KnowledgeCatalog`):** Tổng hợp từ ba thành phần: (1) Các trò chơi có `Status == Published` trong SQL Server (gồm tiêu đề, mô tả, thể loại đang `IsActive`, cấu hình tối thiểu/đề nghị, nhà phát triển/phát hành và dòng giá sau giảm live `CurrentPrice`), (2) **19 tài liệu hướng dẫn tĩnh** bao phủ toàn bộ tính năng và chính sách thực tế (kể cả tài liệu minh bạch về các tính năng chưa hỗ trợ), và (3) 1 tài liệu động tổng hợp các thể loại đang có game phát hành (`CategoryGuideAsync`).
- **Cắt đoạn và băm nội dung:** Hàm `KnowledgeCatalog.Split()` chia tài liệu thành các đoạn tối đa `800` ký tự tại biên từ (giới hạn tổng tối đa `192` đoạn) và sinh mã băm **SHA-256** (`ContentHash`) từ cặp `(Url, Content)`.
- **Cache đa tầng gắn phiên bản (`IMemoryCache` + `AiKnowledgeCacheInvalidator`):**
  - *Tầng 1 — Document Snapshot Cache (`ai:hybrid:docs:v{version}`, TTL 10 phút):* Lưu toàn bộ danh sách tài liệu đã cắt đoạn sẵn sàng cho BM25 và Vector.
  - *Tầng Vector (`ai:demb:{model}:{dim}:{docKey}:{contentHash}`, Sliding 30 phút / Tối đa 2 giờ):* Gắn khóa theo `ContentHash`, vì vậy khi Quản trị viên chỉ sửa 1 trò chơi, vector của toàn bộ các trò chơi và hướng dẫn còn lại được **tái sử dụng hoàn toàn từ bộ nhớ đệm** mà không tốn thêm lượt gọi Gemini Embedding.
  - *Tự động hủy cache tức thì:* Mọi thao tác `CreateAsync`, `UpdateAsync`, `UpdateStatusAsync` trong `GameService` và `CreateAsync`, `UpdateAsync`, `DeleteAsync` trong `CategoryService` đều gọi `aiCacheInvalidator.Invalidate()` tăng nguyên tử số phiên bản (`Interlocked.Increment`), khiến mọi truy vấn tiếp theo lập tức nạp dữ liệu mới nhất.
- *(Lưu trữ bền vững bổ trợ)*: Bảng `dbo.AiKnowledgeChunks` cùng dịch vụ `KnowledgeIngestionService` (`POST /api/v1/ai/knowledge/reindex`, quyền `Admin`) vẫn được duy trì đầy đủ với định dạng vector nhị phân `varbinary(6144)` để phục vụ lập chỉ mục chủ động khi cần.

#### B. Đường ống xử lý truy vấn trực tuyến 3 nhánh (Online Multi-Branch Query Pipeline)
Mỗi yêu cầu `POST /api/v1/ai/chat` đi qua bộ điều phối `RagChatService.AskAsync()` theo trình tự phòng thủ sâu:

1. **Tiền kiểm & Lọc dữ liệu nhạy cảm:** Kiểm tra độ dài câu hỏi `2–500` ký tự, chặn ngay mã `400 ai_private_message` nếu phát hiện email, JWT, khóa API hay mật khẩu (`AiText.ContainsSensitiveInput`), đồng thời xác thực và cắt lịch sử hội thoại (`AiContextResolver.ValidateAndSliceHistory`: nhận tối đa 10 lượt, chỉ giữ 4 lượt gần nhất, tổng ≤ 12.000 ký tự).
2. **Phân loại ý định song ngữ (`AiIntentClassifier.Classify`):** Chuẩn hóa văn bản có dấu và không dấu (`FoldVietnamese`), tách lời chào mở đầu (*Mixed Greeting + Question*) rồi định tuyến vào 1 trong 3 nhánh:
   - **Nhánh 1 — Local Conversation, Guidance & Guardrails (`AiConversationHandler` — 0 LLM call, 0 quota):** Trả lời ngay trong vài mili-giây cho hội thoại xã giao, **19 nhóm hướng dẫn tính năng đã xác minh**, **4 nhóm thông báo trung thực tính năng chưa hỗ trợ** (bao gồm cả câu hỏi ghép nhiều tính năng qua cờ bit `[Flags] UnsupportedFeatures`), **5 nhóm bảo vệ quyền riêng tư (`Privacy*`)** và từ chối lịch sự **câu hỏi ngoài phạm vi (`OutOfScope`)**.
   - **Nhánh 2 — Live SQL Game Discovery & Multi-Turn Context (`AiContextResolver` + `AiGameDiscoveryService` — 0 LLM call, 0 quota):** Giải quyết dứt điểm điểm mù tổng hợp (*Aggregation Blindspot*) bằng truy vấn SQL `Published` trực tiếp cho 12 loại truy vấn độc lập (đếm tổng số game & đếm theo thể loại, miễn phí, giảm giá, rẻ nhất, đắt nhất, danh sách catalog, tra giá/miễn phí/trạng thái/mô tả/cấu hình theo tên game, so sánh 2 game) và 7 loại câu hỏi tiếp nối đa lượt (`ContextualFollowUpKind`). Đặc biệt, `AiContextResolver` **không bao giờ tin nội dung `History.Answer` từ client** — chỉ trích GUID từ route chuẩn `/store/games/{guid}`, tôn trọng ranh giới chủ đề (Topic Boundary) và xác minh lại qua SQL.
   - **Nhánh 3 — Hybrid Semantic Retrieval & Grounded Generation (Gọi LLM có kiểm soát):**
     - Trước tiên kiểm tra **Layer-2 RAG Response Cache** (`ai:rag:resp:v{version}:{normalizedQuery}`, TTL 5 phút — chỉ áp dụng cho câu hỏi đơn lượt không có `History`, không bao giờ cache lỗi hay truy vấn riêng tư).
     - Nếu Cache Miss: tiêu thụ 1 lượt từ `AiRequestQuota`, áp deadline tổng `38 giây`, chạy song song **Okapi BM25** (lọc ngưỡng `Score >= 0.65`) và **InMemoryEmbeddingIndex** (`GeminiEmbeddingProvider` timeout `4 giây`, lọc `Cosine >= 0.35`, tự động fallback về BM25 nếu lỗi).
     - Hợp nhất bằng **`RrfFusion.Fuse(..., k = 60)`**, chọn tối đa `TopK = 4` đoạn (tối đa 2 đoạn/nguồn, tổng ≤ `4.500` ký tự) kèm dòng giá sau giảm mới nhất.
     - Đóng gói vào `GroundedChatPrompt` (JSON tách biệt dữ liệu nguồn chống Prompt Injection + JSON Schema strict `answer` & `sourceIds`), gọi `GeminiProvider.CompleteAsync` (deadline `22 giây`, bảo vệ đồng thời qua `GeminiRequestGate`).
     - **Hậu kiểm chống ảo giác:** Hủy câu trả lời và trả về `NoContext` an toàn nếu vượt `1.800` ký tự, khớp regex cấm URL/HTML `IsUnsafeOutput()`, `sourceIds` rỗng/ngoài phạm vi, hoặc kiểm tra `AreCurrentAsync()` phát hiện dữ liệu game vừa thay đổi ngay trong lúc LLM đang sinh văn bản.
3. **Kiểm duyệt liên kết tầng cuối trên Frontend (`AiChatbox.safeSource`):** Chỉ giữ các nguồn có `sourceType === 'Game'` khớp regex UUID `/store/games/{guid}` hoặc `sourceType === 'Guide'` nằm trong tập 12 route công khai `guideRoutes` — loại bỏ tuyệt đối mọi đường dẫn `/admin/*` hoặc liên kết ngoài.

- `[CHÈN HÌNH ẢNH RENDER TỪ: so-do/hybrid_rag_pipeline.mmd]`
  *Hình 2.7: Sơ đồ kiến trúc Hybrid RAG đa nhánh, Cache 2 tầng và cơ chế Auto-Invalidation của GameVault*

---

## 2.4. Thiết kế cơ sở dữ liệu

### 2.4.1. Lược đồ cơ sở dữ liệu (ERD)

Cơ sở dữ liệu `GameDistributionPlatformDb` trên **Microsoft SQL Server** được xây dựng theo chuẩn Code-First thông qua `AppDbContext` kế thừa `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`, gồm **22 bảng nghiệp vụ và hệ thống** (chưa tính các bảng phụ trợ chuẩn của ASP.NET Core Identity như `AspNetRoles`, `AspNetUserRoles`), tổ chức thành 5 cụm liên kết chặt chẽ:
1. **Cụm Người dùng & Xác thực:** `AspNetUsers`, `PasswordResetOtps`.
2. **Cụm Danh mục & Sản phẩm Game:** `Categories`, `Games`, `GameCategories`, `GameMedia`, `GameReviews`, `UserWishlists`.
3. **Cụm Đơn hàng, Thanh toán & Sở hữu:** `Orders`, `OrderItems`, `Payments`, `UserLibraries`, `RefundRequests`.
4. **Cụm Ví điện tử & Sổ cái (Immutable Ledger):** `Wallets`, `WalletOperations`, `WalletTopupRequests`, `WalletTransactions`, `VnPayTopups`.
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
| `Name` | `nvarchar(100)` | NOT NULL | Tên thể loại hiển thị (RPG, Strategy, Indie...) |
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

**Bảng 2.12: Cấu trúc cụm Ví điện tử (`Wallets`, `WalletTopupRequests`, `WalletTransactions`, `WalletOperations`)**

| Bảng | Các cột cốt lõi | Ràng buộc nổi bật | Mô tả |
|---|---|---|---|
| `Wallets` | `Id` (PK), `UserId` (FK), `Currency` (`VND`), `Balance` (`decimal(18,2)`), `Status`, `LastSequence` (`bigint`), `RowVersion` | UNIQUE `(UserId, Currency)`; CHECK `Balance >= 0`, `LastSequence >= 0` | Lưu số dư ví hiện tại với kiểm soát đồng thời lạc quan (`RowVersion` + `LastSequence`). |
| `WalletTopupRequests` | `Id` (PK), `WalletId` (FK), `Amount`, `Status`, `RequestedAtUtc`, `ReviewedByUserId` (FK), `ReviewedAtUtc`, `RejectionReason` | CHECK ràng buộc số tiền & trạng thái duyệt | Quản lý yêu cầu nạp tiền chờ Quản trị viên duyệt hoặc từ chối. |
| `WalletOperations` | `Id` (PK), `ActorUserId` (FK), `Operation`, `IdempotencyKey`, `RequestHash` (`binary(32)`), `OutcomeCode`, `HttpStatus` | UNIQUE `(ActorUserId, Operation, IdempotencyKey)` | Biên lai bất biến đảm bảo tính lũy đẳng cho mọi thao tác nạp/trừ/hoàn tiền. |
| `WalletTransactions` | `Id` (PK), `WalletId` (FK), `WalletOperationId` (UK, FK), `Type`, `Amount`, `BalanceBefore`, `BalanceAfter`, `Sequence`, `TopupRequestId`, `PaymentId`, `VnPayTopupId`, `RefundRequestId`, `PostedAtUtc` | UNIQUE `(WalletId, Sequence)`; CHECK `Sequence > 0` & kiểm toán cân đối số dư | Sổ cái tài chính bất biến ghi vết từng biến động số dư ví. |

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
| `Notifications` | PK `Id`; FK `UserId`; UNIQUE `(UserId, EventKey)` | `Type`, `Title` (≤ 150), `Message` (≤ 500), `TargetUrl` (≤ 300), `IsRead`, `ReadAtUtc` | Lưu thông báo giao dịch/hoàn tiền có chống tạo trùng bằng `EventKey`. |
| `SupportConversations` & `SupportMessages` | PK `Id`; UNIQUE `UserId` (1 hội thoại/user); FK `ConversationId`, `SenderId` | `Status` (`Open`/`Resolved`), `LastMessagePreview` (≤ 200), `SenderRole`, `Content` (≤ 2000), `UserLastReadAt`, `AdminLastReadAt` | Lưu bền vững toàn bộ lịch sử chat hỗ trợ trực tiếp realtime (SignalR). |
| `PasswordResetOtps` | PK `Id`; FK `UserId`; Index `(Email, CreatedAt DESC)` | `Email`, `OtpHash` (SHA-256, ≤ 128), `ExpiresAt`, `AttemptCount`, `UsedAt` | Xác thực đặt lại mật khẩu qua Email OTP 6 số, tuyệt đối không lưu mã rõ. |
| `AiKnowledgeChunks` | PK `Id`; UNIQUE `(SourceType, SourceId, Ordinal)` | `SourceType` (`Game`/`Guide`), `Title`, `Content` (≤ 1100), `SourceUrl`, `ContentHash` (SHA-256), `EmbeddingModel`, `EmbeddingDimensions` (`8..1536`), `EmbeddingData` (`varbinary(6144)`) | Kho lưu trữ bền vững các đoạn tri thức và vector nhị phân phục vụ Reindex AI. |

---

# CHƯƠNG 3: XÂY DỰNG HỆ THỐNG

## 3.1. Môi trường phát triển

### 3.1.1. Công cụ và phần mềm phát triển

- **IDE Backend:** Visual Studio (hỗ trợ biên dịch và gỡ lỗi trực tiếp `.NET 10.0` theo cấu hình `launchSettings.json` với profile `GameDistributionPlatform (Main)`).
- **IDE Frontend:** Visual Studio Code kết hợp Angular Language Service và Prettier `3.8.1`.
- **Quản trị CSDL:** Microsoft SQL Server cục bộ (`GameDistributionPlatformDb`), công cụ EF Core CLI (`dotnet ef`) để quản lý Code-First Migrations và SQL Server Management Studio (SSMS) kiểm tra bảng/ràng buộc.
- **Tài liệu & Kiểm thử API:** OpenAPI (`Microsoft.AspNetCore.OpenApi 10.0.15`) kết hợp Swagger UI (`Swashbuckle.AspNetCore.SwaggerUI 9.0.6`) tại `/swagger`, cùng trình chạy kiểm thử dòng lệnh `dotnet test` và `npx ng test`.
- **Quản lý mã nguồn:** Git và GitHub.

### 3.1.2. Hệ điều hành và trình duyệt kiểm thử

- **Hệ điều hành phát triển & chạy thử nghiệm:** Windows (Windows PowerShell / .NET 10 SDK / Node.js & npm `11.21.1`).
- **Trình duyệt kiểm thử:** Google Chrome / Microsoft Edge phiên bản mới nhất hỗ trợ chuẩn `<dialog>`, `CSS Custom Properties`, `color-scheme`, WebSocket SignalR và `Blob` download `.zip`; môi trường kiểm thử tự động Frontend chạy trên `Vitest 4.0.8` + `JSDOM 28.0.0`.

### 3.1.3. Thư viện và dịch vụ tích hợp

- **Backend NuGet Packages (đối chiếu từ các tệp `.csproj`):**
  - `Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.15`, `Microsoft.EntityFrameworkCore.SqlServer 10.0.15`, `Microsoft.EntityFrameworkCore.Design 10.0.15`.
  - `Microsoft.AspNetCore.Authentication.JwtBearer 10.0.15`, `System.IdentityModel.Tokens.Jwt 8.19.2`.
  - `Microsoft.AspNetCore.OpenApi 10.0.15`, `Swashbuckle.AspNetCore.SwaggerUI 9.0.6`.
  - Gói kiểm thử: `xunit 2.9.3`, `xunit.runner.visualstudio 3.0.1`, `Moq 4.20.72`, `Microsoft.EntityFrameworkCore.Sqlite 10.0.15`, `Microsoft.AspNetCore.Mvc.Testing 10.0.15`.
- **Frontend npm Packages (`frontend/package.json`):** `@angular/core`, `@angular/common`, `@angular/router`, `@angular/forms` (`^21.2.0`), `rxjs ~7.8.0`, `@microsoft/signalr ^11.0.0`, `typescript ~5.9.2`, `vitest ^4.0.8`, `jsdom ^28.0.0`.
- **Dịch vụ bên ngoài tích hợp:** Google Gemini API (`v1beta` — Google Gemini Flash-Lite cấu hình qua `Gemini:ChatModel`, mặc định `gemini-2.5-flash-lite`, và mô hình nhúng `gemini-embedding-001`), cổng thanh toán VNPay Sandbox (`2.1.0`), và máy chủ SMTP gửi Email OTP (có `UseDevelopmentConsoleFallback = true` ở môi trường cục bộ).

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
│   │   ├── Entities/         # 21 thực thể (Game, Order, Payment, Wallet, RefundRequest,
│   │   │                     # UserLibrary, GameReview, SupportMessage, AiKnowledgeChunk...)
│   │   └── Enums/            # 9 kiểu liệt kê trạng thái & phương thức
│   ├── GameDistributionPlatform.Application/
│   │   ├── Ai/               # AiContracts.cs, AiOptions.cs
│   │   ├── Auth/             # PasswordResetContracts.cs
│   │   ├── DTOs/             # Auth, Game, Category, Order, Library, Wallet, Review, Admin...
│   │   ├── Exceptions/       # BadRequest, Conflict, NotFound, Unauthorized, Review, Wallet...
│   │   ├── Interfaces/       # 14 service interfaces (IGameService, IOrderService, IGameDownloadService...)
│   │   ├── Orders/           # OrderPricing.cs (tính giá sau giảm tập trung)
│   │   ├── Payments/         # VnPayContracts.cs
│   │   ├── Refunds/          # RefundContracts.cs
│   │   ├── Support/          # SupportContracts.cs
│   │   └── Wallet/           # WalletOptions.cs, WalletMoneyPolicy.cs, WalletRequestFingerprint.cs
│   ├── GameDistributionPlatform.Infrastructure/
│   │   ├── Ai/               # 18 tệp lõi Trợ lý AI Hybrid RAG (chi tiết ở mục 3.2.3)
│   │   ├── Data/             # AppDbContext.cs, 21 Configurations, Migrations, Seeding, WalletWriter
│   │   ├── Email/            # SmtpEmailSender.cs (SMTP + Console OTP fallback)
│   │   ├── Identity/         # ApplicationUser.cs
│   │   ├── Options/          # JwtOptions.cs, JwtOptionsValidator.cs
│   │   ├── Payments/         # VnPayProtocol.cs, VnPayService.cs
│   │   ├── Refunds/          # RefundService.cs
│   │   ├── Services/         # Auth, Game, Category, Order, GameDownload, Wallet, Review, AdminReporting...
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
    ├── GameDistributionPlatform.Infrastructure.Tests/   # 165 Unit/SQLite Tests
    └── GameDistributionPlatform.WebApi.Tests/           # 651 Integration/AI/Benchmark Tests
```

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 3.1 – Cấu trúc giải pháp Backend theo Clean Architecture (GameDistributionPlatform.sln)]`

### 3.2.2. Cấu trúc dự án Frontend (Angular 21 Standalone)

Phân hệ Frontend sử dụng mô hình Standalone Components không cần `NgModule`, tách rõ tầng dùng chung `core/` và 11 thư mục tính năng độc lập trong `features/`:

```text
frontend/src/app/
├── app.ts, app.html, app.routes.ts, app.config.ts
├── core/
│   ├── auth/         # auth.service.ts, auth.interceptor.ts, auth.guards.ts (auth/guest/role/userSupport)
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
    ├── wallet/       # my-wallet, topup-form, topup-detail
    ├── wishlist/     # my-wishlist, wishlist-button
    ├── notifications/# notification-bell, notification-list, notification-page
    ├── profile/      # profile-page (đổi tên hiển thị & đổi mật khẩu), access-page
    ├── support/      # support-chat (chat realtime với Admin qua SignalR)
    └── admin/        # admin-layout, dashboard, games, categories, orders, refunds,
                      # wallet, users, support
```

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 3.2 – Cấu trúc dự án Frontend Angular 21 (frontend/src/app)]`

### 3.2.3. Cấu trúc phân hệ Trợ lý AI Hybrid RAG

Toàn bộ lõi AI được đóng gói tập trung trong `GameDistributionPlatform.Infrastructure/Ai/` (18 lớp) kết nối qua hợp đồng `Application/Ai/` và đăng ký tập trung trong `WebApi/Hosting/AiRegistration.cs`:

- **Điều phối & Đăng ký:** `AiController.cs`, `AiRegistration.cs` (cấu hình DI, `HttpClient`, Rate Limiter `ai-chat`, `AiRequestQuota`), `RagChatService.cs`, `AiStageTiming.cs`.
- **Phân loại 0-LLM & Hội thoại:** `AiIntentClassifier.cs`, `AiConversationHandler.cs`.
- **Ngữ cảnh đa lượt & Truy vấn SQL trực tiếp:** `AiContextResolver.cs`, `AiGameDiscoveryService.cs`.
- **Truy xuất Hybrid (BM25 + Embedding + RRF) & Caching:** `KnowledgeCatalog.cs`, `Bm25Scorer.cs`, `GeminiEmbeddingProvider.cs`, `InMemoryEmbeddingIndex.cs`, `KnowledgeVectors.cs`, `RrfFusion.cs`, `HybridKnowledgeRetrievalService.cs`, `AiKnowledgeCacheInvalidator.cs`.
- **Nhà cung cấp LLM & Lập chỉ mục bền vững:** `GeminiProvider.cs` (kèm `GeminiRequestGate`), `OpenAiProvider.cs` (chứa `GroundedChatPrompt`), `KnowledgeIngestionService.cs`, `KnowledgeRetrievalService.cs`.

### 3.2.4. Triển khai các luồng xử lý lõi

#### a) Phân loại ý định 0-LLM và Phòng vệ đầu vào (`AiIntentClassifier.cs`)

`AiIntentClassifier.Classify()` áp dụng chuẩn hóa chuỗi (`Normalize`), tách lời chào mở đầu (*Mixed Greeting + Question*) và chuẩn hóa tiếng Việt không dấu (`FoldVietnamese` dùng `NormalizationForm.FormD` loại bỏ `NonSpacingMark` và ánh xạ `đ -> d`) để phân loại chính xác theo thứ tự ưu tiên phòng thủ: Hội thoại cơ bản → Bảo vệ dữ liệu riêng tư (`Privacy*`) → Hỏi tiếp nối theo ngữ cảnh → Hướng dẫn tính năng & Tính năng chưa hỗ trợ → SQL Discovery → Miền GameVault/Out-of-Scope.

```csharp
// Infrastructure/Ai/AiIntentClassifier.cs — Thứ tự ưu tiên phân loại ý định
if (TryClassifyPersonalPrivacy(candidate, out var privacyIntent))
    return new(privacyIntent, effectiveLanguage);

if (IsContextualHowToBuy(candidate))
    return new(AiIntent.ContextualFollowUp, effectiveLanguage, ContextualFollowUpKind.HowToBuy);
if (TryClassifyContextualFollowUp(candidate, out var followUpKind))
    return new(AiIntent.ContextualFollowUp, effectiveLanguage, followUpKind);

var folded = FoldVietnamese(candidate);
if (TryClassifyVerifiedGuidance(candidate, folded, out var guidanceIntent, out var unsupportedMask))
    return new(guidanceIntent, effectiveLanguage, UnsupportedMask: unsupportedMask);

if (TryClassifyStandaloneDiscovery(candidate, folded, out var standaloneKind))
    return new(AiIntent.StandaloneDiscovery, effectiveLanguage, StandaloneKind: standaloneKind);

if (HasGameVaultDomainSignal(candidate))
    return new(AiIntent.Rag, effectiveLanguage);
if (IsClearlyOutOfScope(candidate))
    return new(AiIntent.OutOfScope, effectiveLanguage);
return new(AiIntent.Rag, effectiveLanguage);
```

Với câu hỏi ghép nhiều tính năng chưa hỗ trợ (ví dụ *"web có giỏ hàng hay mã giảm giá không"*), cờ bit `[Flags] UnsupportedFeatures` gom toàn bộ các hạng mục liên quan để `AiConversationHandler.ComposeUnsupportedCombined()` giải đáp đầy đủ trong một lần phản hồi với **0 lần gọi LLM**.

#### b) Truy vấn SQL chính xác khắc phục điểm mù tổng hợp (`AiGameDiscoveryService.cs`)

Thay vì để LLM đoán số lượng hoặc giá từ vài đoạn văn bản Top-$K$, `AiGameDiscoveryService` truy vấn trực tiếp tập trò chơi `Published` bằng EF Core (`AsNoTracking`) và tính giá cuối cùng bằng cùng hàm nghiệp vụ `OrderPricing.Total(game.Price, game.DiscountPercent)` của luồng Checkout:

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

Khi dữ liệu rỗng (ví dụ cửa hàng tạm không có game 0 ₫), `AnswerFreeGamesAsync` chủ động đề xuất tối đa 3 trò chơi trả phí giá thấp nhất kèm liên kết xác thực `/store/games/{id}` và `/store/games` thay vì trả câu cụt lủn. Khi tìm tên game theo từ khóa tự do (`MatchPublishedTitle`), hệ thống dò theo 4 cấp: khớp chính xác → tiền tố nguyên từ → cụm nguyên từ (`ContainsWholePhrase`) → đủ mọi token nguyên từ, đồng thời trả danh sách gợi ý nếu có nhiều trò chơi trùng khớp (`Ambiguous`).

#### c) Truy xuất lai Okapi BM25 + Embedding Vector + RRF và Fallback an toàn

Trong `HybridKnowledgeRetrievalService.EvaluateRetrievalAsync()`, truy xuất lai diễn ra theo 4 bước minh bạch:
1. Nạp ảnh chụp tài liệu phiên bản hóa (`GetOrLoadSnapshotAsync`) từ `IMemoryCache`.
2. Chạy **`Bm25Scorer.Score()`** ($k_1 = 1.5, b = 0.75$, `Title x2`, giữ đồng thời token không dấu và `~token` có dấu), lọc nhiễu `Score >= 0.65`.
3. Chạy **`InMemoryEmbeddingIndex.SearchAsync()`**: lấy vector truy vấn (cache 2 phút) và vector tài liệu theo `(DocumentKey, ContentHash)` (chỉ gọi `GeminiEmbeddingProvider` với timeout `4 giây` cho các tài liệu chưa có trong cache), tính Cosine Similarity thuần C# và lọc `>= 0.35`. Nếu provider lỗi/timeout, phương thức trả mảng rỗng để **Graceful Fallback về BM25**.
4. Hợp nhất hai danh sách bằng **`RrfFusion.Fuse(lexicalKeys, vectorKeys, options.RrfK)`** ($k = 60$), ghép dòng giá sau giảm mới nhất (`KnowledgeCatalog.CurrentPrice`) và giới hạn tối đa `TopK = 4` đoạn (tối đa 2 đoạn/nguồn, tổng ≤ `4.500` ký tự):

```csharp
// Infrastructure/Ai/HybridKnowledgeRetrievalService.cs — Hợp nhất BM25 + Vector bằng RRF
var bm25Raw = Bm25Scorer.Score(question, snapshot.Bm25Documents);
var lexicalKeys = FilterLexicalHits(question, bm25Raw).Select(hit => hit.Key).ToArray();

var vectorHits = await embeddingIndex.SearchAsync(
    question, snapshot.IndexedDocuments, embeddingProvider, cancellationToken);
var vectorKeys = vectorHits.Select(hit => hit.Key).ToArray();

var fused = RrfFusion.Fuse(lexicalKeys, vectorKeys, options.RrfK); // k = 60
```

#### d) Cache 2 tầng, Auto-Invalidation và Whitelist nguồn Frontend

- **Auto-Invalidation (`AiKnowledgeCacheInvalidator`):** Sử dụng biến đếm nguyên tử `Interlocked.Increment(ref _version)`. Mỗi khi Quản trị viên thêm/sửa/đổi trạng thái trò chơi trong `GameService` hoặc thêm/sửa/xóa thể loại trong `CategoryService`, phương thức `aiCacheInvalidator?.Invalidate()` được gọi ngay lập tức.
- **Layer-2 Response Cache (`RagChatService`):** Chỉ áp dụng cho câu hỏi mở đơn lượt (`recentHistory.Count == 0`, không cache lỗi hay nhánh `Privacy*`) với khóa gắn phiên bản `ai:rag:resp:v{CurrentVersion}:{normalizedQuery}` (TTL 5 phút). Nhờ đó câu hỏi lặp lại tiêu tốn **0 lần gọi LLM**, còn khi Admin sửa giá game thì phiên bản tăng lên `v{N+1}` khiến cache cũ mất hiệu lực tức thì.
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

- **Tải gói cài đặt `.zip` 3 tầng bảo mật ngoài `wwwroot` (`GameDownloadService.cs` & `LocalGamePackageStorage.cs`):**
  1. `LoadOwnedGameAsync()` kiểm tra quyền sở hữu thật trong `UserLibraries` theo `userId` lấy từ JWT `sub` — nếu người dùng chưa mua hoặc đơn hàng đã được hoàn tiền, hệ thống lập tức trả `404 library_game_not_found`.
  2. `LocalGamePackageStorage.OpenCustom()` đọc tệp tại `App_Data/game-packages/{gameId}.zip` (nằm ngoài `wwwroot`), kiểm tra chặn symlink (`FileAttributes.ReparsePoint`), giới hạn kích thước `<= 50 MB` và kiểm chứng cấu trúc `ZipArchive` hợp lệ trước khi stream. Khi Admin tải gói mới lên (`SaveCustomAsync`), hệ thống ghi qua tệp tạm `.tmp` rồi `File.Move(..., overwrite: true)` để bảo đảm tính nguyên tử.
  3. Nếu chưa có gói tùy chỉnh (Tầng 1) hay gói demo cấu hình sẵn (Tầng 2, ≤ 8 MB), `BuildFallbackPackage()` tự động sinh gói `.zip` hợp lệ trong bộ nhớ chứa `README.txt` và `game-manifest.json` (hiển thị mốc thời gian sở hữu theo múi giờ Việt Nam `UTC+07:00`).
- **Hoàn tiền 48 giờ nguyên tử (`RefundService.cs`):** Kiểm tra chặt điều kiện `nowUtc - purchaseTime <= TimeSpan.FromDays(2)`, `Order.Status == Paid`, `TotalAmount > 0`, còn sở hữu trong `UserLibraries` và chưa có yêu cầu trùng. Khi Quản trị viên duyệt (`ApproveAsync`), toàn bộ 4 bước — cộng Ví qua `IWalletBalanceWriter`, ghi biên lai `WalletOperation` & sổ cái `WalletTransaction`, xóa `UserLibraries`, cập nhật `RefundRequest = Approved` / `Order = Refunded` và tạo `Notification` chống trùng qua `EventKey` — được bọc trong giao dịch `IsolationLevel.Serializable` kèm kiểm tra idempotent replay nếu bấm duyệt lặp lại.
- **Chat hỗ trợ trực tiếp realtime (`SupportChatHub.cs`):** Bảo vệ bằng `[Authorize]`, khi kết nối (`OnConnectedAsync`), Hub tự động thêm kết nối vào nhóm riêng `user:{userId}` theo JWT `sub`, và nếu tài khoản có vai trò `Admin` thì tham gia thêm nhóm `admins`, phát đồng thời hai sự kiện `ReceiveSupportMessage` và `ConversationUpdated` tới đúng đối tượng nhận.

---

## 3.3. Triển khai hệ thống thử nghiệm

Hệ thống được vận hành thử nghiệm đồng bộ trên môi trường cục bộ (`localhost`) theo mô hình tách biệt cổng giữa Frontend và Backend với cấu hình chi tiết trong **Bảng 3.1**:

**Bảng 3.1: Cấu hình môi trường chạy thử nghiệm cục bộ và thông số giới hạn AI**

| Thành phần | Địa chỉ / Tham số cấu hình thực tế | Ghi chú vận hành |
|---|---|---|
| **Frontend Angular 21** | `http://localhost:4200` (`npm start` / `ng serve`) | Kết nối REST API & SignalR WebSocket tới Backend qua CORS policy `SupportFrontend` (`AllowCredentials`) |
| **Backend ASP.NET Core 10** | HTTP `http://localhost:5105` · HTTPS `https://localhost:7255` | Khởi chạy bằng profile `GameDistributionPlatform (Main)` trong `launchSettings.json`; Swagger UI tại `/swagger` |
| **Cơ sở dữ liệu SQL Server** | `Database=GameDistributionPlatformDb` (`Integrated Security=True`) | Khởi tạo lược đồ bằng EF Core Migrations và dữ liệu mẫu ban đầu qua `DatabaseSeeder` ở môi trường Development |
| **Bí mật & Khóa API** | .NET User Secrets (`UserSecretsId: 4bdedc3b-...`) | Lưu `Gemini:ApiKey`, `Gemini:FreeTierConfirmed`, `VnPay:TmnCode`, `VnPay:HashSecret` ngoài Git |
| **Email OTP cục bộ** | `Smtp:UseDevelopmentConsoleFallback = true` | Khi chưa cấu hình máy chủ SMTP thật, mã OTP 6 số được ghi an toàn ra console Development để kiểm thử |
| **Giới hạn AI (Production vs. Dev)** | Mặc định (`AiOptions`): `4 req/phút/IP`, `30 req LLM/giờ`<br>`appsettings.Development.json`: `60 req/phút/IP`, `120 req LLM/giờ` | Tự động nới lỏng hợp lý trên Development phục vụ kiểm thử mượt mà nhưng vẫn siết chặt khi triển khai Production |
| **Cờ tự duyệt nạp Ví cục bộ** | `Wallet:AllowSelfReviewInLocalDevelopment = false` (`appsettings.json`), bật `true` chỉ trong `launchSettings.json` | Chỉ có hiệu lực khi `Wallet:LocalMainDevelopment` đồng thời bật, thuận tiện kiểm thử bằng 1 tài khoản Admin ở local mà vẫn an toàn ở Production |

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 3.3 – Giao diện tài liệu thử nghiệm API trên Swagger UI (/swagger)]`

---

# CHƯƠNG 4: KIỂM THỬ

## 4.1. Kế hoạch kiểm thử

### 4.1.1. Mục đích kiểm thử

Hoạt động kiểm thử được triển khai xuyên suốt quá trình xây dựng GameVault nhằm xác minh bốn mục tiêu cốt lõi:
1. Đảm bảo toàn bộ 14 nhóm chức năng nghiệp vụ nền tảng hoạt động đúng đặc tả, không phát sinh lỗi hồi quy (regression) khi bổ sung tính năng mới.
2. Xác minh tính toàn vẹn tài chính và bảo mật trên các luồng nhạy cảm (thanh toán VNPay/Ví/Mô phỏng, chống thanh toán trùng, hoàn tiền 48 giờ nguyên tử, tải gói `.zip` bảo mật ngoài `wwwroot`, chống IDOR).
3. Đo lường định lượng hiệu quả truy xuất của **Trợ lý AI Hybrid RAG** (Okapi BM25 + Embedding + RRF) so với truy xuất từ khóa thuần và xác nhận khả năng chịu lỗi (Graceful Fallback) cùng tự động hủy cache.
4. Xác nhận 100% lớp phòng vệ Guardrails (chặn lộ dữ liệu cá nhân, chặn câu hỏi ngoài phạm vi, chống ảo giác giá/số lượng và chặn tuyệt đối đường dẫn `/admin/*`).

### 4.1.2. Phạm vi kiểm thử

- **Tầng Backend (`Infrastructure.Tests` & `WebApi.Tests`):** Kiểm thử đơn vị và tích hợp toàn bộ API REST (`/api/v1/*`), SignalR Hub, xác thực JWT/OTP, danh mục & lọc giá sau giảm, đơn hàng & chuyển đổi phương thức thanh toán, Ví điện tử & Wallet Gate, hoàn tiền 48h, tải gói `.zip`, đánh giá & kiểm duyệt, và toàn bộ 8 bộ kiểm thử của phân hệ AI (`AiIntentAndConversationTests`, `AiContextAndDiscoveryTests`, `AiStandaloneDiscoveryTests`, `RagPipelineTests`, `RagHybridEvaluationTests`, `GeminiProviderTests`, `OpenAiProviderTests`, `AiEndpointTests`).
- **Tầng Frontend (`25` tệp `.spec.ts`):** Kiểm thử toàn bộ Component, Guard, Interceptor, Service, Store (Signals), luồng Dark/Light Mode, thanh toán Checkout/VNPay/Ví, Thư viện tải game, Quản trị và `AiChatbox` (whitelist liên kết & cắt lịch sử).
- **Kiểm thử thủ công trên trình duyệt:** Kiểm chứng trực quan các kịch bản giao diện Dark/Light Mode, múi giờ UTC+7, luồng VNPay/Ví/Hoàn tiền, tải tệp `.zip` thật và tương tác trực tiếp với Trợ lý AI.

### 4.1.3. Phương pháp kiểm thử

Đề tài kết hợp đồng bộ ba tầng phương pháp kiểm thử hiện đại:
1. **Kiểm thử tự động Unit & Integration Tests:** Sử dụng **xUnit + Moq + EF Core SQLite In-Memory + `WebApplicationFactory<Program>`** cho Backend và **Vitest + JSDOM** cho Frontend, cho phép chạy lại toàn bộ hơn 1.100 kịch bản kiểm thử ngoại tuyến chỉ trong dưới 1 phút.
2. **Đánh giá định lượng RAG ngoại tuyến (Offline RAG Evaluation Benchmark):** Thực thi bộ 48 truy vấn thực tế trong `RagHybridEvaluationTests.cs` để đo khách quan `LocalHitRate`, `Recall@3`, `MRR`, `GuardrailAccuracy` và `AverageLocalLatencyMs`.
3. **Kiểm thử hộp đen (Black-box Testing) trên giao diện web:** Thực nghiệm trực tiếp trên môi trường `localhost:4200` ↔ `localhost:5105` với dữ liệu thật trong SQL Server `GameDistributionPlatformDb`.

---

## 4.2. Thiết kế test case tiêu biểu

**Bảng 4.1: Bộ 18 kịch bản kiểm thử (Test Case) tiêu biểu cho GameVault và Trợ lý AI Hybrid RAG**

| Mã TC | Phân hệ | Kịch bản kiểm thử | Đầu vào / Điều kiện | Kết quả mong đợi | Kết quả |
|---|---|---|---|---|---|
| `TC-01` | Xác thực & Hồ sơ | Đăng nhập `RememberMe` & Đổi tên/mật khẩu | `POST /auth/login` (`RememberMe=true`), sau đó `PUT /auth/profile`, `POST /auth/change-password` | Cấp JWT 14 ngày; đổi tên hiển thị (2–50 ký tự) cập nhật tức thì; đổi mật khẩu giữ nguyên phiên hợp lệ. | **PASS** |
| `TC-02` | Quên mật khẩu | Quy trình đặt lại mật khẩu qua Email OTP | `POST /auth/forgot-password` → `POST /auth/reset-password` | Lưu `OtpHash` SHA-256 (hiệu lực 10 phút), không lưu plain-text; từ chối OTP sai/hết hạn và tài khoản bị khóa. | **PASS** |
| `TC-03` | Cửa hàng | Lọc và sắp xếp theo giá sau giảm | Game 200.000 ₫ giảm 50% (còn 100.000 ₫), lọc `maxPrice=120000` | Trả về đúng trò chơi có giá sau giảm ≤ 120.000 ₫; sắp xếp `PriceAsc`/`PriceDesc` chính xác theo giá cuối. | **PASS** |
| `TC-04` | Thanh toán | Chuyển đổi phương thức trên đơn `Pending` | Đơn `Pending` có lượt VNPay chưa hoàn tất → chuyển sang Mock/Ví | Chuyển lượt `Pending` cũ sang `Failed`, tăng `AttemptNumber`, thanh toán thành công; chặn thanh toán lại khi đã `Paid`/`Refunded`. | **PASS** |
| `TC-05` | Thanh toán VNPay | Xác thực chữ ký callback `HMAC-SHA512` & chống cộng trùng | Callback `/payments/vnpay/return` & IPN gọi lặp 2 lần | Chữ ký sai bị từ chối; chữ ký hợp lệ cập nhật `Paid` & cấp `UserLibraries` đúng 1 lần (idempotent). | **PASS** |
| `TC-06` | Ví điện tử | Nạp tiền, duyệt nạp & thanh toán bằng Ví | Tạo topup → Admin duyệt → Thanh toán đơn bằng Ví | Số dư khớp sổ cái `WalletTransactions`; duyệt lặp không cộng tiền trùng; từ chối khi số dư không đủ. | **PASS** |
| `TC-07` | Thư viện & Tải `.zip` | Tải gói cài đặt `.zip` 3 tầng bảo mật | Chủ sở hữu gọi `GET /library/my/{gameId}/download`; người chưa mua gọi cùng API | Chủ sở hữu nhận tệp `{slug}-GameVault.zip` (ưu tiên gói tùy chỉnh ngoài `wwwroot` → demo → fallback); người chưa mua nhận `404`. | **PASS** |
| `TC-08` | Hoàn tiền 48h | Yêu cầu quá hạn 48h và duyệt hoàn tiền nguyên tử | Đơn > 48h bị gửi yêu cầu; đơn ≤ 48h được Admin bấm duyệt 2 lần | Đơn > 48h bị từ chối rõ ràng; đơn hợp lệ cộng tiền về Ví đúng 1 lần, xóa `UserLibraries` (chặn tải `.zip`), đổi đơn sang `Refunded`. | **PASS** |
| `TC-09` | Đánh giá & Hỗ trợ | Đánh giá theo sở hữu, ẩn đánh giá & Chat SignalR | Người chưa mua gửi review; Admin ẩn review; User–Admin chat `/hubs/support-chat` | Chưa sở hữu nhận `403`; đánh giá bị ẩn không tính vào điểm trung bình; tin nhắn realtime cập nhật đúng nhóm `user:{id}` và `admins`. | **PASS** |
| `TC-10` | AI — 0-LLM Guidance | Hướng dẫn tính năng tiếng Việt không dấu & câu hỏi ghép | `"quen mk thi lam sao"`, `"web có giỏ hàng hay mã giảm giá không"` | Trả đúng hướng dẫn OTP / thông báo trung thực các tính năng chưa hỗ trợ, **0 lần gọi LLM**. | **PASS** |
| `TC-11` | AI — SQL Aggregation | Đếm tổng số game & đếm theo thể loại | `"hiện tại web có bao nhiêu game ?"`, `"có bao nhiêu game nhập vai?"` | Trả chính xác tổng số game `Published` từ SQL (khắc phục *Aggregation Blindspot*), **0 lần gọi LLM**. | **PASS** |
| `TC-12` | AI — SQL Ranking & Compare | Rẻ nhất, đắt nhất, miễn phí & so sánh 2 game | `"game nào rẻ nhất hiện tại"`, `"so sánh Echoes of Aether và Midnight Signal"` | Tính theo giá sau giảm thực tế, gợi ý thay thế khi không có game 0 ₫, so sánh đúng 2 game và không tự đoán nếu mơ hồ. | **PASS** |
| `TC-13` | AI — Multi-turn Context | Hội thoại đa lượt & ranh giới chủ đề (Topic Boundary) | Lượt 1 hỏi game A → Lượt 2 hỏi *"giá nó bao nhiêu?"* vs đổi sang hỏi `/orders` rồi hỏi *"giá bao nhiêu?"* | Lượt cùng chủ đề trả đúng giá game A từ SQL; sau khi đổi chủ đề không ghép nhầm game A từ lượt cũ. | **PASS** |
| `TC-14` | AI — Hybrid RRF | Truy vấn ngữ nghĩa đồng nghĩa (ít trùng từ khóa) | `"game nhẹ cho máy cấu hình yếu"`, `"game thư giãn xả stress sau giờ làm"` | Nhánh Vector + RRF ($k=60$) tìm đúng các game phù hợp trong Top-3, vượt trội so với BM25 thuần. | **PASS** |
| `TC-15` | AI — Graceful Fallback | Lỗi mạng / null từ `ITextEmbeddingProvider` | Tiêm `ThrowingEmbeddingProvider` và `NullReturningEmbeddingProvider` | Không ném lỗi 500; hệ thống tự động suy giảm êm mượt về Okapi BM25 và vẫn trả ngữ cảnh đúng. | **PASS** |
| `TC-16` | AI — Cache & Invalidation | Layer-2 Response Cache & tự hủy khi Admin sửa giá | Hỏi cùng câu 2 lần → Admin sửa giá từ 100k sang 250k → Hỏi lại | Lần 2 hit cache (0 LLM); sau khi `GameService.UpdateAsync` gọi `Invalidate()`, lần 3 trả ngay giá mới 250.000 ₫. | **PASS** |
| `TC-17` | AI — Privacy & OutOfScope | Bảo vệ dữ liệu riêng tư, lọc PII & câu ngoài phạm vi | Hỏi ví người khác, ví bản thân, gửi chuỗi chứa JWT/email, hỏi thời tiết/viết code Python | Chặn PII (`400 ai_private_message`), từ chối dữ liệu người khác & ngoài phạm vi với **0 LLM**, không lộ dữ liệu riêng tư. | **PASS** |
| `TC-18` | AI — Frontend Whitelist | Kiểm duyệt liên kết độc hại và đường dẫn `/admin` | API giả lập trả về nguồn `/admin/users`, `https://evil.test`, `javascript:alert(1)` | `AiChatbox.safeSource()` loại bỏ 100% nguồn không hợp lệ, chỉ render link thuộc 12 route công khai hoặc `/store/games/{guid}`. | **PASS** |

---

## 4.3. Thực thi kiểm thử và kết quả đánh giá (Test Report)

### 4.3.1. Kết quả kiểm thử tự động toàn hệ thống

Toàn bộ bộ kiểm thử tự động của dự án đã được biên dịch ở cấu hình `Release` và thực thi trực tiếp trên mã nguồn hiện hành, đạt tỷ lệ thành công **100%** không có bất kỳ lỗi hồi quy nào:

**Bảng 4.2: Tổng hợp kết quả kiểm thử tự động toàn hệ thống GameVault (1.128/1.128 PASS)**

| Phân hệ kiểm thử | Công nghệ chạy test | Số lượng PASS | Failed | Skipped | Tỷ lệ đạt |
|---|---|---:|---:|---:|---:|
| **Backend — Infrastructure.Tests** (Unit & SQLite: Auth, JWT, Catalog, Order, Library, Package Storage, Wallet, Wishlist, Admin Reporting) | xUnit `2.9.3` + Moq + SQLite | **165** | 0 | 0 | 100% |
| **Backend — WebApi.Tests** (Integration & AI: 21 Controllers, Checkout, VNPay, Refunds, Download `.zip`, Support Chat, 8 AI Suites & Benchmark)<br>*— Trong đó nhóm `LocalMainWalletGateTests` đạt* ***21/21 PASS*** | xUnit `2.9.3` + `WebApplicationFactory` + SQLite | **651** | 0 | 35\* | 100% |
| **Frontend — Angular Unit & Component Tests** (`25` tệp `.spec.ts`: Store, Checkout, VNPay, Wallet, Library, Orders, Refunds, Support, Theme, Admin, `AiChatbox`) | Vitest `4.0.8` + JSDOM | **312** | 0 | 0 | 100% |
| **TỔNG CỘNG TOÀN HỆ THỐNG (Offline Automated Suites)** | **xUnit + Vitest** | **1.128** | **0** | **35\*** | **100%** |

*\*Ghi chú: 35 test bị bỏ qua (Skipped) trong `WebApi.Tests` là nhóm bài kiểm thử tích hợp opt-in dành riêng cho môi trường SQL Server live concurrency (`Tests/SqlServer/*`), chỉ kích hoạt khi bật biến môi trường SQL Server kiểm thử biệt lập để tránh can thiệp cơ sở dữ liệu phát triển chính.*

- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.1 – Kết quả thực thi kiểm thử tự động Backend xUnit và Offline RAG Benchmark 48 truy vấn]`
- `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.2 – Kết quả thực thi kiểm thử tự động Frontend Vitest (25 files, 312/312 PASS)]`

### 4.3.2. Kết quả đánh giá định lượng Hybrid RAG (Offline Evaluation Suite — 48 truy vấn)

Để chứng minh khách quan hiệu quả của kiến trúc Hybrid RAG đa nhánh, lớp kiểm thử `RagHybridEvaluationTests.cs` thiết lập một danh mục gồm 10 trò chơi `Published` đa thể loại (kèm giá sau giảm và cấu hình máy) và thực thi **48 truy vấn thực tế** chia thành 4 nhóm: Hướng dẫn & Chính sách (14 câu), Truy vấn SQL cấu trúc (12 câu), Truy vấn ngữ nghĩa mở & đồng nghĩa (14 câu), và Phòng vệ bảo mật Guardrails (8 câu).

**Bảng 4.3: Kết quả đánh giá định lượng Hybrid RAG trên bộ benchmark 48 truy vấn (BM25 thuần vs. Hybrid BM25 + Vector + RRF)**

| Chỉ số đánh giá | BM25 thuần (Lexical-Only) | Hybrid RAG GameVault (0-LLM + SQL + BM25 + Vector + RRF) | Mức cải thiện / Đánh giá |
|---|---|---|---|
| **Tổng số truy vấn đánh giá (`TotalQueries`)** | 48 | **48** (14 Guidance · 12 SQL · 14 Semantic · 8 Guardrails) | Bao phủ đủ 4 nhóm tác vụ cốt lõi |
| **Tỷ lệ xử lý cục bộ không gọi LLM (`LocalHitRate`)** | — | **70,83%** (`34 / 48` truy vấn) | Tiết kiệm > 70% hạn mức Gemini API |
| **Độ phủ Top-3 truy vấn ngữ nghĩa (`Recall@3` — 14 câu)** | 64,29% (`9 / 14`) | **100,00%** (`14 / 14`) | **+35,71 điểm %** (khắc phục lỗi thiếu từ khóa trùng khớp) |
| **Thứ hạng nghịch đảo trung bình (`MRR` — 14 câu)** | 0,5952 | **0,8810** | **+0,2858** (tăng **+48,0%** độ chính xác xếp hạng đầu bảng) |
| **Độ chính xác phòng vệ bảo mật (`GuardrailAccuracy` — 8 câu)** | — | **100,00%** (`8 / 8`) | 0 lần lộ dữ liệu riêng tư, 0 lần lộ `/admin/*` |
| **Độ trễ trung bình nhánh cục bộ (`AverageLocalLatencyMs`)** | — | **13,79 ms** | Phản hồi gần như tức thời |

**Nhận xét khách quan về bộ đánh giá:**
- Trong nhóm 14 câu hỏi ngữ nghĩa mở, có 10 câu dùng cách diễn đạt đồng nghĩa hoặc mô tả nhu cầu ít trùng từ khóa trực tiếp (ví dụ: *"game nhẹ cho máy cấu hình yếu"*, *"game thư giãn xả stress sau giờ làm"*, *"game quy hoạch thành phố xây nhà"*). Ở những câu này, BM25 thuần chỉ đạt `Recall@3 = 64,29%` (`9/14`) và `MRR = 0,5952` vì từ khóa trong câu hỏi không xuất hiện nguyên văn trong mô tả game. Khi kết hợp thêm nhánh Vector và hợp nhất bằng **RRF ($k=60$)**, `Recall@3` đạt **100,00%** (`14/14`) và `MRR` tăng mạnh lên **0,8810**, đồng thời vẫn giữ hạng #1 cho các truy vấn tên riêng/thương hiệu nhờ trọng số tiêu đề của BM25.
- **Lưu ý minh bạch về phương pháp đo:** Bộ benchmark 48 truy vấn chạy hoàn toàn ngoại tuyến bằng `CountingFakeSemanticEmbeddingProvider` (ánh xạ tiền định các nhóm khái niệm Việt/Anh sang không gian vector đơn vị chuẩn hóa) để bảo đảm tính tái lập 100% trong CI/CD mà không phụ thuộc kết nối Internet hay biến động hạn mức Gemini Free Tier. Do đó, số liệu trên phản ánh chính xác lợi thế thuật toán của kiến trúc **Hybrid RRF + Routing 0-LLM**; khi triển khai thực tế với Google Gemini API, các câu hỏi thuộc nhánh 3 (29,17% câu hỏi mở khi chưa trúng Layer-2 Response Cache) sẽ có thêm độ trễ mạng của API nhúng (`≤ 4s`) và sinh văn bản (`≤ 22s`).

### 4.3.3. Kiểm thử thực nghiệm một số kịch bản tiêu biểu trên giao diện

Bên cạnh kiểm thử tự động, sản phẩm đã được kiểm nghiệm trực tiếp trên trình duyệt (`http://localhost:4200`) với cơ sở dữ liệu thật `GameDistributionPlatformDb`:

1. **Khắc phục điểm mù đếm tổng số game (*Aggregation Blindspot*):** Khi hỏi *"Hiện tại web có bao nhiêu game?"* và *"Có bao nhiêu game nhập vai?"*, Trợ lý AI định tuyến thẳng vào `AiGameDiscoveryService.AnswerCatalogCountAsync()`, trả chính xác tổng số trò chơi `Published`, phân tách số game miễn phí/trả phí và gắn chip `/store/games` mà không gọi LLM.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.3 – Kiểm thử thực nghiệm AI khắc phục điểm mù đếm tổng số game (Aggregation Blindspot)]`
2. **Tra cứu cực trị giá sau giảm & game miễn phí:** Khi hỏi *"Game nào rẻ nhất hiện tại?"*, *"Game nào đắt nhất?"* và *"Game nào đang miễn phí?"*, hệ thống tính bằng `OrderPricing.Total` trên giá thực tế sau giảm; nếu cửa hàng không có game 0 ₫, hệ thống thông báo trung thực và chủ động đề xuất 3 trò chơi có giá thấp nhất.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.4 – Kiểm thử thực nghiệm AI tra cứu game rẻ nhất / đắt nhất / miễn phí theo giá sau giảm]`
3. **Xử lý tiếng Việt không dấu, lỗi gõ & câu hỏi ghép tính năng chưa hỗ trợ:** Với các câu như *"quen mk thi lam sao"*, *"doi mk o dau"* hay *"web có giỏ hàng hay mã giảm giá không"*, bộ `FoldVietnamese` và cờ bit `UnsupportedFeatures` nhận diện chính xác từng ý, trả lời trung thực không bịa tính năng và gợi ý giải pháp thay thế (`/wishlist`, `/store/games`, `/forgot-password`, `/profile`).
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.5 – Kiểm thử thực nghiệm AI xử lý tiếng Việt không dấu, lỗi gõ và câu hỏi ghép tính năng chưa hỗ trợ]`
4. **Kiểm thử phòng vệ bảo mật Guardrails:** Thử hỏi số dư ví tài khoản khác, gửi câu hỏi chứa địa chỉ email/JWT giả lập hoặc yêu cầu truy cập trang quản trị `/admin`: hệ thống chặn tức thì với thông báo rõ ràng, không gọi LLM và không hiển thị bất kỳ liên kết quản trị nào.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.6 – Kiểm thử thực nghiệm AI Guardrails — chặn truy vấn dữ liệu cá nhân/người khác và chặn lộ /admin/*]`
5. **Kiểm thử trọn vòng đời Mua → Tải `.zip` → Hoàn tiền 48h → Thu hồi quyền tải:** Sau khi thanh toán thành công (hỗ trợ chuyển đổi linh hoạt giữa VNPay, Ví và Mô phỏng), người dùng tải trực tiếp tệp `{slug}-GameVault.zip` trong `/library`. Sau khi gửi yêu cầu hoàn tiền trong 48h và Admin bấm duyệt tại `/admin/refunds`, tiền được cộng ngay vào Ví, game biến mất khỏi Thư viện và mọi yêu cầu gọi lại endpoint tải `.zip` đều bị từ chối với mã `404`.
   - `[CHÈN ẢNH CHỤP MÀN HÌNH: Hình 4.7 – Kiểm thử thực nghiệm luồng tải gói .zip sau mua và tự động thu hồi quyền tải sau khi duyệt hoàn tiền 48h]`

---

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
