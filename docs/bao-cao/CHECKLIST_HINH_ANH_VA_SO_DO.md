# CHECKLIST HÌNH ẢNH VÀ SƠ ĐỒ CẦN CHÈN VÀO FILE WORD

Tài liệu này liệt kê **đúng thứ tự** toàn bộ sơ đồ mã nguồn (trong `docs/bao-cao/so-do/`) và ảnh chụp màn hình cần chuẩn bị để dán nhanh vào file Word mẫu của Trường Đại học Quy Nhơn, khớp 100% với **Danh mục Hình ảnh** trong báo cáo.

---

## Phần A — Danh sách 8 sơ đồ mã nguồn (PlantUML & Mermaid trong `docs/bao-cao/so-do/`)

> **Cách xuất ảnh PNG/SVG sắc nét để chèn Word:**
> - **Tệp `.puml` (PlantUML):** Dán nội dung vào [PlantUML Web Server](https://www.plantuml.com/plantuml/) hoặc dùng tiện ích *PlantUML* trên VS Code → Export PNG (nên chọn độ phân giải cao / SVG rồi chuyển PNG).
> - **Tệp `.mmd` (Mermaid):** Dán nội dung vào [Mermaid Live Editor](https://mermaid.live/) → chọn **Light theme** (nền trắng cho đẹp khi in Word) → Export PNG (`2x` / `3x`).

| Số Hình | Tên Hình trong Báo cáo | Tệp mã nguồn | Loại sơ đồ | Vị trí chèn |
|---|---|---|---|---|
| **Hình 2.1** | Biểu đồ ca sử dụng tổng quan hệ thống GameVault | `docs/bao-cao/so-do/usecase_tong_quan.puml` | PlantUML | Chương 2 — Mục 2.1.3 |
| **Hình 2.2** | Biểu đồ ca sử dụng phân hệ Trợ lý AI Hybrid RAG | `docs/bao-cao/so-do/usecase_ai_rag.puml` | PlantUML | Chương 2 — Mục 2.1.3 |
| **Hình 2.3** | Biểu đồ hoạt động luồng Mua / Nhận game & Tải `.zip` (US-01) | `docs/bao-cao/so-do/activity_us01_mua_tai_game.puml` | PlantUML | Chương 2 — Mục 2.2.1 |
| **Hình 2.4** | Biểu đồ hoạt động luồng Yêu cầu & Xử lý Hoàn tiền 48h (US-02) | `docs/bao-cao/so-do/activity_us02_hoan_tien.puml` | PlantUML | Chương 2 — Mục 2.2.1 |
| **Hình 2.5** | Biểu đồ hoạt động Trợ lý AI Hybrid RAG & Guardrails (US-03 & US-04) | `docs/bao-cao/so-do/activity_ai_rag.puml` | PlantUML | Chương 2 — Mục 2.2.1 |
| **Hình 2.6** | Sơ đồ kiến trúc tổng quát hệ thống GameVault | `docs/bao-cao/so-do/kien_truc_tong_quat.mmd` | Mermaid | Chương 2 — Mục 2.3.1 |
| **Hình 2.7** | Sơ đồ kiến trúc Hybrid RAG đa nhánh, Cache 2 tầng & Auto-Invalidation | `docs/bao-cao/so-do/hybrid_rag_pipeline.mmd` | Mermaid | Chương 2 — Mục 2.3.3 |
| **Hình 2.8** | Lược đồ cơ sở dữ liệu quan hệ (ERD) của GameVault trên SQL Server | `docs/bao-cao/so-do/erd_gamevault.mmd` | Mermaid | Chương 2 — Mục 2.4.1 |

---

## Phần B — Danh sách 25 ảnh cần chụp / chèn theo đúng thứ tự báo cáo

*(Khuyến nghị chụp trình duyệt ở độ rộng `1440×900` hoặc `1920×1080`, tỷ lệ zoom `100%`, không dính thanh bookmarks hay thông báo cá nhân.)*

### Trang bìa
- [ ] **Logo QNU:** `[CHÈN LOGO TRƯỜNG ĐẠI HỌC QUY NHƠN]` — Lấy trực tiếp từ file Word mẫu của Khoa CNTT Trường Đại học Quy Nhơn.

### Chương 1 — Ứng dụng tương tự (3 ảnh)
- [ ] **Hình 1.1:** Giao diện cửa hàng và trang chi tiết trò chơi trên **Steam** (`https://store.steampowered.com/`).
- [ ] **Hình 1.2:** Giao diện cửa hàng **Epic Games Store** (`https://store.epicgames.com/`).
- [ ] **Hình 1.3:** Giao diện nền tảng phân phối game **GOG.com** (`https://www.gog.com/`).

### Chương 3 — Xây dựng hệ thống (3 ảnh)
- [ ] **Hình 3.1:** Ảnh chụp cây Solution Explorer của `backend/GameDistributionPlatform.sln` trong Visual Studio (thấy rõ 4 project Clean Architecture + 2 project Tests).
- [ ] **Hình 3.2:** Ảnh chụp cây thư mục `frontend/src/app` trong VS Code (thấy rõ `core/`, `shared/`, `features/`).
- [ ] **Hình 3.3:** Ảnh chụp giao diện Swagger UI tại `http://localhost:5105/swagger` (hiển thị các nhóm endpoint `/api/v1/*`).

### Chương 4 — Kiểm thử & Đánh giá (7 ảnh)
- [ ] **Hình 4.1:** Ảnh chụp Terminal kết quả chạy `dotnet test` Backend (`165/165` Infrastructure + `651/651` WebApi) và bảng in `GAMEVAULT HYBRID RAG OFFLINE EVALUATION REPORT` (48 truy vấn).
- [ ] **Hình 4.2:** Ảnh chụp Terminal kết quả chạy `npx ng test --watch=false` Frontend Vitest (`25 test files`, `312/312 PASS`).
- [ ] **Hình 4.3:** Ảnh chụp khung Trợ lý AI trả lời câu *"Hiện tại web có bao nhiêu game?"* và *"Có bao nhiêu game nhập vai?"* (khắc phục *Aggregation Blindspot*).
- [ ] **Hình 4.4:** Ảnh chụp khung Trợ lý AI trả lời câu *"Game nào rẻ nhất hiện tại?"*, *"Game nào đắt nhất?"* và *"Game nào đang miễn phí?"*.
- [ ] **Hình 4.5:** Ảnh chụp khung Trợ lý AI trả lời câu không dấu *"quen mk thi lam sao"* và câu ghép *"web có giỏ hàng hay mã giảm giá không"*.
- [ ] **Hình 4.6:** Ảnh chụp khung Trợ lý AI từ chối câu hỏi về ví/tài khoản người khác và cảnh báo khi nhập dữ liệu nhạy cảm (0 link `/admin/*`).
- [ ] **Hình 4.7:** Ảnh ghép hoặc ảnh chụp thao tác bấm **Tải game** `.zip` tại `/library/:gameId` sau khi mua và trạng thái game đã được gỡ khỏi Thư viện sau khi Admin duyệt hoàn tiền 48h.

### Chương 5 — Giao diện Sản phẩm (12 ảnh)
- [ ] **Hình 5.1:** Giao diện Trang chủ (`http://localhost:4200/store`) — nên ghép 2 ảnh cạnh nhau (trái: **Dark Mode**, phải: **Light Mode**) cho thấy rõ thanh điều hướng có số dư Ví, chuông thông báo và nút Mặt trời/Mặt trăng.
- [ ] **Hình 5.2:** Giao diện Danh mục Cửa hàng (`http://localhost:4200/store/games`) đang áp dụng bộ lọc thể loại và khoảng giá sau giảm.
- [ ] **Hình 5.3:** Giao diện Trang chi tiết trò chơi (`http://localhost:4200/store/games/:id`) hiển thị giá giảm, cấu hình Tối thiểu/Đề nghị và phần Đánh giá 1–5 sao.
- [ ] **Hình 5.4:** Giao diện Trang Thanh toán (`http://localhost:4200/checkout/:id/payment`) hiển thị các tab chuyển đổi giữa **VNPay**, **Ví của tôi** và **Thanh toán mô phỏng**.
- [ ] **Hình 5.5:** Giao diện Thư viện của tôi (`http://localhost:4200/library` hoặc `/library/:gameId`) hiển thị nút **Tải game** gói `.zip`.
- [ ] **Hình 5.6:** Giao diện Lịch sử đơn hàng (`http://localhost:4200/orders`) kèm hộp thoại gửi **Yêu cầu hoàn tiền** trong 48 giờ.
- [ ] **Hình 5.7:** Giao diện Ví của tôi (`http://localhost:4200/wallet`) hiển thị số dư hiện tại, nút tạo yêu cầu nạp tiền và bảng lịch sử giao dịch.
- [ ] **Hình 5.8:** Giao diện Hồ sơ cá nhân (`http://localhost:4200/profile` — đổi tên hiển thị & đổi mật khẩu) và/hoặc Hỗ trợ trực tiếp (`http://localhost:4200/support` — chat realtime với Admin).
- [ ] **Hình 5.9:** Giao diện Trợ lý AI GameVault đang mở trên trang Store (hiển thị nút nổi, 4 gợi ý nhanh hoặc cuộc hội thoại nhiều lượt có chip liên kết nguồn và nút **Chat với Admin**).
- [ ] **Hình 5.10:** Giao diện Dashboard Quản trị (`http://localhost:4200/admin`) hiển thị KPI 7/30 ngày, biểu đồ doanh thu, Top 5 game bán chạy và các badge đếm mục chờ xử lý bên sidebar.
- [ ] **Hình 5.11:** Giao diện Quản lý trò chơi (`http://localhost:4200/admin/games` và biểu mẫu `/admin/games/:id/edit` phần upload gói `.zip`).
- [ ] **Hình 5.12:** Giao diện Quản trị tác vụ vận hành: Hoàn tiền (`/admin/refunds`), Nạp tiền (`/admin/wallet/topups`) và Hỗ trợ trực tiếp (`/admin/support`).

