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

