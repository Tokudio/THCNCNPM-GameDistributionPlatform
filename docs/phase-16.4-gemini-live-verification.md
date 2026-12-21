# Phase 16.4 – Gemini Live RAG Verification

Ngày kiểm tra 18/12/2026. Workspace `D:\Workspace\GameDistributionPlatform`.

## A. Executive Summary

**LIVE GEMINI RAG PENDING – MAIN BACKEND RESTART / ADMIN LOGIN**

Gemini Embedding và Chat API đã phản hồi HTTP 200 bằng key thật của project Free Tier được chủ dự án xác nhận. Source hiện tại đã build thành công và toàn bộ automated regression PASS. Main đang chạy phiên Debug cũ chưa có GeminiProvider. Chưa có phiên Admin đăng nhập trong Chrome kiểm thử, nên Reindex, live semantic retrieval và citations chưa thực hiện.

## B. Gemini API Key Configuration

**Gemini API Key: PRESENT**

Đã xác minh UserSecretsId của WebApi, file User Secrets thuộc Windows profile chạy Backend, `Ai:Provider=Gemini` và `Gemini:FreeTierConfirmed=true`. Hai cấu hình không nhạy cảm này được lưu trong lượt live verification ngay trước Phase 16.4 sau xác nhận của chủ dự án. Key hiện có được giữ nguyên. Cấu hình mặc định source là `gemini-3.5-flash-lite`, `gemini-embedding-001` và 512 dimensions.

Launch profile Main dùng Development environment. DI chọn duy nhất Gemini trong source mới, không fallback sang OpenAI. Phiên Backend cũ vẫn chưa nạp DI mới.

## C. Main Process & Ports

| Thành phần | PID | Executable/Command |
| --- | --- | --- |
| Backend HTTP 5105, HTTPS 7255 | 19240 | `backend/src/GameDistributionPlatform.WebApi/bin/Debug/net10.0/GameDistributionPlatform.WebApi.exe` |
| Angular localhost:4200 | 34208 | `C:\Program Files\nodejs\node.exe` chạy Angular CLI `ng.js serve` từ frontend |

Backend khởi động lúc 15:15:16 ngày 18/12/2026, tiến trình cha PID 23204 là `VsDebugConsole.exe`. Các DLL Debug hiện có được build ngày 17/12 trước khi GeminiProvider được thêm. Đối chiếu binary xác nhận Infrastructure DLL cũ không có GeminiProvider. Một request nội bộ từ lượt kiểm tra trước trên cùng PID trả HTTP 503, code `ai_index_empty`.

Đã build Release và Debug đúng thư mục `bin/Debug/local-main` của profile Main mới. Main cũ vẫn hoạt động. Không dừng PID 19240 hoặc 34208, không khởi động Backend thứ hai.

## D. Free Tier Verification

Chủ dự án xác nhận project Google AI Studio `GamePlatform` đang dùng Free Tier và có quota cho hai model. Tài liệu Google liệt kê Standard Free Tier cho cả hai model. Flash-Lite hỗ trợ structured output, embedding hỗ trợ output dimensionality tùy chỉnh.

Nguồn [Models](https://ai.google.dev/gemini-api/docs/models), [Pricing](https://ai.google.dev/gemini-api/docs/pricing), [Rate limits](https://ai.google.dev/gemini-api/docs/rate-limits), [Embeddings](https://ai.google.dev/gemini-api/docs/embeddings).

Hai probe đã được thực thi trong lượt ngay trước Phase 16.4, cùng ngày, với một request cho mỗi model. Dùng lại kết quả thực tế này giúp tránh tiêu tốn quota do probe lặp lại. Số quota còn lại chính xác của project chưa được đối chiếu độc lập.

## E. Gemini Chat Model Test

| Kiểm tra | Kết quả |
| --- | --- |
| Model | gemini-3.5-flash-lite |
| Method | generateContent |
| HTTP | 200 |
| Thời gian | 1244 ms |
| Finish reason | STOP |
| Candidate count | 1 |
| Structured JSON | PASS |
| Source ID theo schema test | 1 |

Đây là probe GenerateContent trực tiếp với context công khai tối thiểu. Main RAG generation vẫn chờ Reindex.

## F. Gemini Embedding Model Test

| Kiểm tra | Kết quả |
| --- | --- |
| Model | gemini-embedding-001 |
| Method | embedContent |
| Task | RETRIEVAL_QUERY |
| HTTP | 200 |
| Thời gian | 950 ms |
| Dimensions | 512 |
| Finite và nonzero | PASS |

Không có 401, 403, 404, 429 hoặc provider error trong hai probe. Không gọi lại liên tục, không bật billing hoặc sử dụng paid tools.

## G. 512 Dimensions & Normalization

Gemini thực tế trả đúng 512 giá trị finite và nonzero. GeminiProvider thực hiện L2 normalization qua source đã có và được kiểm thử trong automated tests. Kiểm tra norm của các vector được lưu thực tế trên Main vẫn PENDING vì bảng AI rỗng.

## H. Admin Reindex

Endpoint hiện có `POST /api/v1/ai/knowledge/reindex` yêu cầu Admin Authorization. Đã xác minh Main identity và migration history. Ước tính từ public catalog 11 game là 11 game chunks cộng 7 verified guides, tổng 18 chunks. Năm câu hỏi E2E bổ sung tối đa 5 query embeddings và 5 chat calls. Tổng nhu cầu tiếp theo dự kiến 23 Embedding và tối đa 5 Chat requests.

Chrome được mở để chủ dự án tự đăng nhập Admin. Trong 210 giây chờ không quan sát thấy request Login thành công. Backend Debug mới cũng chưa được nạp. Reindex được giữ ở trạng thái PENDING, không có request ghi chỉ mục.

## I. Knowledge Chunk Count

Trước và sau Phase 16.4, `AiKnowledgeChunks` có 0 rows. Migration `20261217005432_AddAiKnowledgeChunks` đã áp dụng từ Phase 16. Kiểm tra ContentHash, duplicate keys, model identity và vector norm đã lưu còn chờ reindex thật.

## J. Semantic Retrieval

Source RAG dùng cùng provider/model/dimensions, cosine similarity, kiểm tra published/current content. Các tests offline đã PASS. Live Retrieval PENDING.

## K. Gemini LLM Generation

Direct Gemini structured generation probe PASS. Câu hỏi Strategy, Tiny Tactics, My Library, Free Claim và unknown knowledge thông qua RAG Main vẫn PENDING. Không có câu trả lời giả hoặc live Chat POST trong Phase 16.4.

## L. Citation Validation

Backend hiện có kiểm tra source IDs và tạo citations từ retrieved sources. Đã xác minh Tiny Tactics tồn tại, thuộc category Strategy và API Game Detail phản hồi HTTP 200. Citations do live RAG sinh ra chưa có để kiểm tra.

## M. Chrome Main E2E

| Hạng mục | Kết quả |
| --- | --- |
| Store, Games, Categories | PASS, HTTP 200, 11 game/8 categories |
| Game Detail | HTTP 200 |
| Reviews list và summary | HTTP 200 |
| Login form | PASS |
| Login Admin/auth me | PENDING, chưa có đăng nhập trong phiên kiểm thử |
| My Library, Wishlist, Notifications, Orders, Admin Dashboard | PENDING, cần Admin session |
| Chatbox mở/đóng | PASS |
| Responsive 390 px, Dark Theme | PASS |
| Browser console errors | 0 |
| Live RAG, citations và loading sau generation | PENDING |

Một Chrome kiểm thử tương tác đã mở trang Login và chờ chủ dự án nhập thông tin trực tiếp. PID 33980 kết thúc sau timeout. Sau đó public Chrome smoke test xác minh Game Detail, Reviews, Chatbox/mobile và Login form, PID 34460 đã thoát. Không ghi password hoặc JWT.

## N. Backend/Frontend Regression

| Kiểm tra | Kết quả thực tế |
| --- | --- |
| .NET Release build (lượt kiểm tra trước, source hiện tại) | PASS, 0 errors |
| .NET Debug local-main build | PASS, 0 errors |
| Infrastructure offline tests | 162/162 PASS |
| WebApi offline tests | 355/355 PASS |
| Backend total | 517/517 PASS |
| TypeScript app/spec | PASS |
| Angular production build | PASS |
| Vitest | 257/257 PASS |
| Total automated tests | 774/774 PASS |

Cảnh báo NuGet NU1902/NU1903 ở dependency Identity/Bcl.Cryptography và SCSS budget Store Header/Game Catalog vẫn xuất hiện. Cảnh báo được ghi nhận từ Phase 16.3. Source nghiệp vụ, dependencies và styles không thay đổi trong Phase 16.4.

## O. Database Preservation

Main database là `GameDistributionPlatformDb`, instance `LAPTOP-UI1V2NBG`. Đối chiếu row counts và SHA-256 fingerprints 24 bảng trước và sau đều trùng khớp. AI table riêng vẫn 0 rows. Không apply migration, không thay đổi Identity, Wallet, Orders, Payments, Reviews, Notifications, Library hoặc dữ liệu khác.

## P. Git Safety

Branch `main`, HEAD `647ebf5eeb387123021bdce4ef4cd233cdaa0fd0`. Staging trống. `git diff --check` và `git diff --cached --check` PASS. Giữ nguyên các thay đổi Phase 16 trước đó và năm file IDE cache dirty. Phase 16.4 chỉ bổ sung báo cáo này, không sửa business source, commit hoặc push.

## Q. Remaining Issues

1. Chủ dự án cần dừng phiên Debug Backend cũ PID 19240 rồi chạy lại profile `GameDistributionPlatform (Main)`, hoặc xác nhận quyền thay đúng phiên Backend Debug này để agent thực hiện. Angular 4200 đang hoạt động.
2. Đăng nhập Admin trong Chrome kiểm thử bằng tài khoản hiện có. Không cần tạo lại Gemini API Key.
3. Kiểm tra quota hiện tại nếu có thay đổi, sau đó chạy Reindex đúng một lần và đối soát 18 chunks dự kiến. Kiểm tra vector norm, model identity, ContentHash và duplicate.
4. Chạy năm câu hỏi RAG thật, kiểm tra citations và chức năng cần authenticated session.

## R. Final Acceptance

**LIVE GEMINI RAG PENDING – MAIN BACKEND RESTART / ADMIN LOGIN**

Gemini Free Tier direct provider tests PASS, build và 774 automated tests PASS, public Chrome Main smoke PASS. Chưa đạt MAIN LIVE VERIFIED do Backend đang chạy binary cũ và chưa có Admin login trong phiên Chrome kiểm thử. Main vẫn phục vụ tại các cổng cố định với PID 19240 và 34208. Không có Backend hay Angular mới được khởi động.
