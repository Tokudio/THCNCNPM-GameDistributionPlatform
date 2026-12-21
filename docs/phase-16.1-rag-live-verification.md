# Phase 16.1 — RAG Live Verification

## A. Executive Summary

Main đã đọc được cấu hình AI sau khi thay tiến trình cũ bằng bản Release mới. OpenAI nhận request embedding thật và trả `429 credit_balance_exhausted`. Đây là blocker cho việc tạo embeddings, lập chỉ mục và kiểm chứng câu trả lời RAG.

## B. AI Configuration Status

`Ai:ApiKey` là **PRESENT**. Profile `GameDistributionPlatform (Main)` chạy trong Development. AI bật khi cấu hình key có giá trị. Source không có cờ `Ai:Enabled` riêng.

## C. User Secrets Verification

Đã đối chiếu UserSecretsId trong Web API với đúng file User Secrets của tài khoản Windows hiện tại. Kiểm tra chỉ trả trạng thái key có giá trị. Không phát hiện biến môi trường ghi đè các mục AI được kiểm tra hoặc key AI trong launch profile. Web API đọc cấu hình AI một lần khi đăng ký singleton.

## D. Backend Process & Ports

Ban đầu PID `9064` chạy `bin/Debug/local-main/GameDistributionPlatform.WebApi.dll`. Sau lần dừng đầu, một phiên Visual Studio PID `31168` giữ cổng bằng `bin/Debug/net10.0/GameDistributionPlatform.WebApi.exe` cũ. Phiên đó trả HTTP 307 qua 5105 và HTTP 404 cho AI qua proxy. Sau khi thay đúng PID, Main dùng bản `bin/Release/net10.0/GameDistributionPlatform.WebApi.dll` với PID `30736` trên 5105 và 7255. Angular PID `32580` tiếp tục dùng 4200. SHA-256 của DLL Release là `535A0C1FD3B43ED088C502A8C55AD6BD146AE08E36D268754F09984D362F4046`. Bản Debug mặc định của Visual Studio cũng đã build lại và kiểm tra có AI và Reviews controller.

## E. Root Cause of ai_not_configured

PID `9064` khởi động lúc 08:01:39 và file User Secrets được ghi lúc 08:10:51 ngày 17/12/2026. PID đó trả `503 ai_not_configured` cả trực tiếp và qua proxy. Sau restart đúng profile, cùng endpoint chuyển sang `503 ai_index_empty`. OpenAPI công bố đủ route chat và Admin reindex.

## F. OpenAI Provider Connectivity

Một request HTTPS thật tới `POST /v1/embeddings` với câu kiểm tra công khai trả HTTP **429** sau 2.124 ms. Mã lỗi là `credit_balance_exhausted` và loại lỗi là `insufficient_quota`. Không có vector hợp lệ. OpenAI xác định mã này là organization đã hết prepaid credits. [OpenAI API Error Codes](https://developers.openai.com/api/docs/guides/error-codes)

## G. Embedding Model

Request kiểm tra dùng `text-embedding-3-small`, 512 chiều. Cấu hình model giữ mặc định.

## H. Chat Model

Model cấu hình là `gpt-5.4-mini`. Lượt kiểm thử không đi tới Responses API vì bước embedding bị chặn.

## I. Admin Reindex

Route `POST /api/v1/ai/knowledge/reindex` có trong OpenAPI và yêu cầu Admin. Lượt reindex được dừng trước khi gọi endpoint vì provider đã trả mã hết credit ở phép thử tối thiểu.

## J. Knowledge Chunk Count

Baseline và hậu kiểm của `dbo.AiKnowledgeChunks` đều có 0 dòng. Việc đối chiếu model, dimensions, ContentHash và duplicate trên các embedding thật cần dữ liệu từ lần reindex thành công.

## K. Semantic Retrieval

Offline regression bao phủ cosine, lọc game Published, Top-K và kiểm tra giá hiện tại. Lượt Main dừng ở trạng thái `ai_index_empty` trước retrieval.

## L. Live LLM Response

**BLOCKED** do provider không cấp embedding. Không có nội dung trả lời mô phỏng trong lượt kiểm thử Main.

## M. Citation Verification

Việc mở link Tiny Tactics từ citation của câu trả lời thật phụ thuộc vào reindex và generation. Suite offline tiếp tục kiểm tra việc chỉ sử dụng source ID hợp lệ và route nội bộ.

## N. Chrome Main E2E

Chrome mở Chatbox trên Store ở desktop và 390 px. Request từ trình duyệt trả `503 ai_index_empty`, UI hiển thị “Trợ lý AI đang chờ lập chỉ mục dữ liệu.” Không ghi nhận lỗi JavaScript trong phiên kiểm thử. Store có 11 game, Categories có 8 mục và Guest Reviews trả 200. Login, My Library, Wishlist, Notifications và Admin Dashboard đạt trên Main. Bốn câu hỏi nghiệp vụ phụ thuộc provider và chỉ mục.

## O. Security Testing

Probe gửi một câu kiểm tra công khai, đọc key chỉ trong tiến trình chẩn đoán và chỉ lưu các trường HTTP status, mã lỗi và thời gian. Kiểm thử prompt injection và yêu cầu nhạy cảm ở lớp live bị chặn bởi việc chưa có dữ liệu RAG. Suite offline bao phủ việc tách instructions khỏi nội dung nguồn, phản hồi lỗi đã loại bỏ raw diagnostic và kiểm tra quyền Admin.

## P. Files Modified

`docs/phase-16.1-rag-live-verification.md`. Lỗi cấu hình được xử lý bằng build và restart đúng binary. Không thay đổi source hoặc launch profile.

## Q. Backend Regression

Release Build đạt sau khi chạy restore. Lần build với `--no-restore` ban đầu thiếu tham chiếu package. Offline **489/489** đạt, gồm 162 Infrastructure và 327 Web API. Release Build vẫn phát cảnh báo NuGet advisory ở các dependency có sẵn.

## R. Frontend Regression

TypeScript app/spec, Angular Production Build và Vitest **249/249** đạt. Angular build vẫn có hai cảnh báo SCSS budget từ trước.

## S. Main Database Preservation

Main là `GameDistributionPlatformDb`, DB ID 30, có 11 game Published và migration cuối `20261217005432_AddAiKnowledgeChunks`. Số dòng và SHA-256 của 24 mục đối chiếu khớp trước và sau Chrome, gồm các bảng nghiệp vụ và EF history. Bảng AI có 0 dòng. Không chạy schema deployment.

## T. Git Safety

Nhánh `main`, HEAD `647ebf5eeb387123021bdce4ef4cd233cdaa0fd0`. Thay đổi Phase 16 và cache IDE đã có từ trước tác vụ. Published Demo khớp 127/127 checksum. Staging trống. Không commit hoặc push.

## U. Remaining Issues

Organization gắn với API key hiện không còn prepaid credits. Sau khi có credit, cần kiểm tra lại provider rồi thực hiện đúng một lượt Admin reindex. Các bước sau là xác minh chunks, làm bốn câu hỏi nghiệp vụ, thử các giới hạn an toàn và mở citation trong Chrome.

## V. Final Acceptance

**PHASE 16.1 — BLOCKED ON OPENAI CREDITS.** Backend đã nạp key và nối được đến OpenAI. Live RAG chưa đạt điều kiện nghiệm thu.
