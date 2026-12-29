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

