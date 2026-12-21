# Phase 16 — GameVault AI Assistant

## A. Architecture Review

Phase 16 dùng AppDbContext và conventions Controller, DI, ProblemDetails, route Store và quyền Admin hiện có. Catalog và Reviews giữ nguyên. Baseline Git trên `main` là `647ebf5eeb387123021bdce4ef4cd233cdaa0fd0`.

## B. RAG Pipeline

Admin gọi reindex để lọc nguồn, chia đoạn, tạo embedding và lưu SQL Server. Chat tạo embedding cho câu hỏi, xếp hạng semantic, xác minh context với dữ liệu hiện tại rồi gọi OpenAI Responses. Backend chỉ xuất citation đã xác minh. Angular hiển thị kết quả bằng text.

## C. Knowledge Sources

Game Published cung cấp tên, mô tả và thể loại công khai đang active. Hướng dẫn dựa trên luồng đăng ký, đăng nhập, tìm kiếm, Claim game, My Library và màn hình Reviews hiện có. Hướng dẫn tổng hợp thể loại đọc các game đang Published. Hệ thống không lấy raw review, tài khoản, đơn hàng, thanh toán hoặc Wallet làm nguồn.

## D. Chunking Strategy

Đoạn lấy tối đa 800 ký tự từ nội dung, ưu tiên ngắt ở khoảng trắng và giữ nguyên cặp surrogate. Mỗi đoạn mang tên nguồn. Mô tả game được giới hạn ở 4.000 ký tự. SHA-256 của URL và nội dung, cùng model và dimensions, quyết định có tái sử dụng embedding hay không.

## E. Embedding Model

Mặc định `text-embedding-3-small` với 512 chiều, cấu hình qua `Ai:EmbeddingModel` và `Ai:Dimensions`. Mỗi call ingestion gửi tối đa 12 đoạn. Adapter kiểm tra thứ tự index, dimensions và số hữu hạn trong vector. [OpenAI Create embeddings](https://developers.openai.com/api/reference/resources/embeddings/methods/create)

## F. Vector Storage

`dbo.AiKnowledgeChunks` lưu float32 little-endian trong `varbinary(6144)`, tương thích SQL Server hiện có. Unique index khóa cặp nguồn và số thứ tự đoạn. Index riêng hỗ trợ lọc model và dimensions. Một lần reindex giữ các đoạn khớp, tạo lại phần đổi và xóa đúng các đoạn thừa của chỉ mục AI. SaveChanges ghi đồng thời các thay đổi cuối.

## G. Retrieval Algorithm

Query đọc tối đa 192 ứng viên và lọc lại trạng thái Published. C# tính cosine similarity, mặc định ngưỡng 0,35 và Top-K 4. Context giới hạn 4.500 ký tự nội dung và tên nguồn. Backend đối chiếu hash với catalog hiện tại. Giá niêm yết và mức giảm lấy trực tiếp từ SQL và được đối chiếu lại sau khi mô hình trả lời. Nếu thiếu context hoặc dữ liệu đổi trong lúc sinh, backend trả câu báo chưa tìm thấy thông tin.

## H. LLM Integration

Backend dùng Responses API với model cấu hình được, mặc định `gpt-5.4-mini`. Output JSON có answer và danh sách ID nguồn. Backend kiểm tra ID và tạo link nội bộ theo route thật, ví dụ `/store/games/{gameId}`. Câu trả lời có hạn mức 450 output token. [GPT-5.4 mini](https://developers.openai.com/api/docs/models/gpt-5.4-mini) · [Structured Outputs](https://developers.openai.com/api/docs/guides/structured-outputs)

## I. RAG Security

Prompt hệ thống tách khỏi câu hỏi và context. Backend kiểm tra nguồn, loại email/JWT/API key có mẫu nhận diện được và chặn đường dẫn do mô hình tự đưa vào câu trả lời. Provider nhận câu hỏi và các đoạn công khai đã chọn. Request không kèm tools, state hội thoại, hồ sơ hay JWT ứng dụng. Adapter không ghi request headers hoặc body vào log. `store=false` được gửi ở cấp Responses API. Model không có quyền thao tác SQL, tài khoản hoặc tài chính.

## J. Backend API

| Method và route | Quyền | Kết quả |
| --- | --- | --- |
| `POST /api/v1/ai/chat` | Guest, giới hạn theo IP và toàn tiến trình | Answer, danh sách citation hoặc ProblemDetails |
| `POST /api/v1/ai/knowledge/reindex` | Admin đã xác thực | Số đoạn tạo embedding, dùng lại và xóa |

Chat nhận trường `message` dài 2–500 ký tự sau trim. Provider thiếu cấu hình trả `503 ai_not_configured`. Chỉ mục chưa sẵn sàng trả `503 ai_index_empty`. Adapter ánh xạ giới hạn, credentials, lỗi provider và timeout sang mã phù hợp.

## K. Angular Chatbox UI

Chatbox nổi trên Store, catalog và Game Detail. Panel hỗ trợ Enter để gửi, Shift+Enter để xuống dòng, nguồn trích dẫn, trạng thái trống, đang tải và lỗi. Nút gửi khóa khi request đang chạy. Hội thoại tạm lưu trong component, tối đa 8 lượt trước khi xóa hội thoại. Mỗi câu hỏi gửi độc lập. Citations phải khớp route nội bộ hợp lệ.

## L. EF Core Migration

Migration `20261217005432_AddAiKnowledgeChunks` chỉ tạo bảng tri thức với constraints, index và một dòng EF history. EF xác nhận snapshot khớp model. SHA-256 của SQL đã review là `8ECB90E075D4C4CDF6FD101109838A2AD43D6FF679758AD2B6D1388F066AEB8B`.

## M. Main Database Preservation

Main được xác minh qua DB ID 30, GUID `ca3cdd46-1a97-4b70-acbe-2b8feda584b3` và SQL Server instance hiện có. Full COPY_ONLY có CHECKSUM vượt `RESTORE HEADERONLY` và `RESTORE VERIFYONLY WITH CHECKSUM`. Backup set `8740d3e8-586a-4d79-b2ec-7da79735fa0c`. SHA-256 bản backup `E769A8646280C2F631D4BCFBDC7BCBA0B6AEED778F098CE3F6BA3594CD501619`. 23 bảng đã tồn tại khớp số dòng và SHA-256 sau migration. EF history tăng 8 lên 9. Sau Chrome, cả 24 mục đối chiếu gồm EF history vẫn khớp baseline sau migration. Bảng AI có 0 dòng.

## N. Backend Tests

.NET Release Build đạt. Offline **489/489**, gồm 162 Infrastructure và 327 Web API. Kiểm thử ingestion, chunk, idempotency, cosine, Top-K, grounding, nguồn, Published, giá hiện tại, ranh giới prompt, validation, rate limit và lỗi provider qua doubles. Build phát cảnh báo `NU1900` khi không truy cập được feed và `NU1902/NU1903` cho dependencies đã có trong các project kiểm thử và DemoBootstrap. Phase 16 bổ sung 0 package.

## O. Frontend Tests

TypeScript app/spec, Angular Production Build và Vitest **249/249** đạt. Kiểm thử mở/đóng, keyboard, loading, citation an toàn, lỗi cấu hình và quota. Build còn hai cảnh báo SCSS budget từ trước.

## P. Chrome Main E2E

Chrome mở Store trên `4200`, thấy 11 game, mở và đóng chatbox, kiểm tra empty state, nhập câu hỏi và gửi bằng Enter. `POST /api/v1/ai/chat` nhận `503 ai_not_configured` cả trực tiếp ở `5105` và qua proxy. Giao diện hiển thị “Trợ lý AI chưa được cấu hình.” Kiểm tra Dark Theme và kích thước panel đạt ở desktop và 390 px. OpenAPI có cả chat và reindex. Chưa có lượt tạo embedding, sinh câu trả lời hoặc mở citation từ provider thật.

## Q. AI Provider Configuration

Dùng **Manage User Secrets** của Web API và đặt khóa cấu hình `Ai:ApiKey`, hoặc cung cấp biến môi trường `Ai__ApiKey` hay `OPENAI_API_KEY` cho Backend. Khởi động lại profile `GameDistributionPlatform (Main)`. Sau đó, dùng phiên Admin được phép gọi `POST /api/v1/ai/knowledge/reindex` qua Swagger trước khi thử chat. Khi đổi model embedding hoặc dimensions, chạy reindex lại. Tại thời điểm kiểm thử, Main trả `ai_not_configured` và chưa thực hiện indexing. [OpenAI Developer quickstart](https://developers.openai.com/api/docs/quickstart)

## R. Cost/Rate Limit Controls

Chat giới hạn 4 lượt/phút theo bucket IP và 30 lượt/giờ toàn tiến trình theo mặc định. Reindex yêu cầu Admin và tối đa một lượt mỗi 5 phút. Backend hủy call provider sau 12 giây và toàn bộ reindex sau 90 giây. Tập index MVP tối đa 192 đoạn. Angular có giới hạn một request đang chạy.

## S. Existing Feature Regression

Suite backend và frontend hiện có được chạy cùng các test Phase 16. Chrome Main xác nhận Store, Categories, Guest Reviews, Login, My Library, Notifications và Admin Dashboard hoạt động. Backend PID `9064` phục vụ 5105/7255 với profile Main. Angular PID `19860` phục vụ 4200. Published Demo khớp 127/127 checksum.

## T. Git Safety

Thay đổi Phase 16 nằm trong working tree. Ba file `.vs` dirty có từ đầu phiên. Staging trống, không commit hoặc push.

## U. Remaining Risks

Giới hạn theo tiến trình sẽ đặt lại khi khởi động lại và chưa dùng quota chung nhiều instance. Cần đánh giá ngưỡng cosine với dữ liệu tiếng Việt thực tế khi có provider. RAG giảm câu trả lời thiếu căn cứ, nhưng lựa chọn bằng chứng vẫn dựa một phần vào mô hình.

## V. Final Acceptance

**IMPLEMENTED – LIVE AI VERIFICATION PENDING**

## Giải thích cho sinh viên

1. **RAG** tìm dữ liệu liên quan trước khi gửi ngữ cảnh cho mô hình trả lời.
2. **Embedding** là dãy số thể hiện đặc trưng ngữ nghĩa của văn bản.
3. **Vector storage** lưu embedding để so câu hỏi mới với dữ liệu đã lập chỉ mục.
4. **Cosine similarity** so hướng hai vector để đo độ gần nhau về ngữ nghĩa.
5. **Chunking** chia văn bản dài thành đoạn đủ nhỏ để truy xuất đúng phần liên quan.
6. **Retrieval** chọn bằng chứng. **Generation** diễn đạt câu trả lời dựa trên bằng chứng đó.
7. **Hallucination** giảm khi có bằng chứng, nhưng mô hình vẫn có thể hiểu sai hoặc chọn sai căn cứ.
8. **API key** đặt ở backend vì mã Angular và request từ browser có thể xem được.
9. **Prompt injection** xuất hiện khi nội dung câu hỏi hoặc tài liệu chứa chỉ dẫn nhằm đổi hành vi mô hình.
10. **Orders và Payments** cần người dùng xác nhận và các luồng nghiệp vụ có phân quyền. Chatbox chỉ hỗ trợ tra cứu.
