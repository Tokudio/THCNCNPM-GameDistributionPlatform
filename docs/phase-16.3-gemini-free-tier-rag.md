# Phase 16.3 – Gemini Free Tier RAG

Ngày kiểm tra 18/12/2026. Workspace `D:\Workspace\GameDistributionPlatform`.

## A. Executive Summary

**IMPLEMENTED – GEMINI API KEY PENDING**

Provider mặc định của source mới là Gemini. Hai implementation Embedding và Chat đã được tích hợp với RAG pipeline và kiểm thử offline. Main tiếp tục phục vụ Store ổn định bằng phiên Debug hiện có. Việc nạp bản Backend mới và gọi Gemini thật còn chờ API Key cùng xác nhận Free Tier của project.

## B. Source Review

Đã đọc AiController, AiOptions, AI contracts, OpenAiProvider, DI, KnowledgeCatalog, KnowledgeIngestionService, KnowledgeRetrievalService, KnowledgeVectors, RagChatService, entity, EF configuration, exception handler, rate limiting, tests và Angular Chatbox/API service. Pipeline hiện có phù hợp để thay provider thông qua abstraction. Các endpoint, SQL schema, UI component và kiểm tra citations được tái sử dụng.

## C. Main Baseline

Branch `main`, HEAD `647ebf5eeb387123021bdce4ef4cd233cdaa0fd0`. Staging trống. Những thay đổi Phase 16 trước đó và năm file IDE cache dirty đã có từ đầu lượt.

| Thành phần | Tiến trình đã xác minh | Trạng thái |
| --- | --- | --- |
| Backend HTTP 5105, HTTPS 7255 | PID 34516, WebApi.exe trong `bin/Debug/net10.0` của repository | Đang chạy |
| Angular localhost:4200 | PID 21604, `node.exe` chạy Angular CLI `ng.js serve` của repository | Đang chạy |
| Database | `GameDistributionPlatformDb`, instance `LAPTOP-UI1V2NBG` | Read-only verification PASS |
| Games/Categories qua proxy | HTTP 200, 11 game Published và 8 categories | PASS |
| AiKnowledgeChunks trước triển khai | 0 rows | Đã xác minh |
| Baseline regression | Backend 489, Vitest 255 | PASS theo Phase 16.2 |

## D. Gemini Free Tier Eligibility

Trang pricing chính thức liệt kê Standard Free Tier cho `gemini-3.5-flash-lite` và `gemini-embedding-001`. Model chat có hỗ trợ structured outputs. Embedding model hỗ trợ retrieval task types và output dimensionality tùy chỉnh. Google tính quota theo project và model. Project Free Tier cũng có điều khoản sử dụng dữ liệu để cải thiện sản phẩm.

Nguồn đối chiếu [Google pricing](https://ai.google.dev/gemini-api/docs/pricing), [Flash-Lite model](https://ai.google.dev/gemini-api/docs/models/gemini-3.5-flash-lite), [Embeddings](https://ai.google.dev/gemini-api/docs/embeddings), [Rate limits](https://ai.google.dev/gemini-api/docs/rate-limits).

**Project eligibility, quota và live API support cho 512 dimensions vẫn PENDING.** Chưa có key để xác minh các quyền riêng của project. Lượt này không phát sinh lời gọi Gemini, OpenAI, Batch API hoặc thay đổi billing.

## E. Gemini API Configuration

**Gemini API Key: MISSING** trong User Secrets của WebApi và biến môi trường Gemini được kiểm tra. UserSecretsId hiện có được tái sử dụng.

| Configuration | Giá trị mặc định của source mới |
| --- | --- |
| `Ai:Provider` | `Gemini` |
| `Gemini:ChatModel` | `gemini-3.5-flash-lite` |
| `Gemini:EmbeddingModel` | `gemini-embedding-001` |
| `Gemini:EmbeddingDimensions` | 512 |
| `Gemini:FreeTierConfirmed` | false |
| `Gemini:ApiKey` | User Secrets hoặc server-side configuration |

Để chạy live, chủ dự án kiểm tra [Google AI Studio](https://aistudio.google.com/api-keys) và [quota của project](https://aistudio.google.com/rate-limit?timeRange=last-28-days), xác nhận project đang dùng Free Tier và cả hai model có quota sử dụng. `FreeTierConfirmed` là xác nhận của chủ dự án sau bước này. Backend không có dữ liệu độc lập để tự xác định billing tier của key.

Từ repository root, dùng PowerShell nhập API Key cục bộ bằng chế độ ẩn ký tự.

```powershell
$projectPath = 'backend/src/GameDistributionPlatform.WebApi'
$geminiSecret = Read-Host 'Gemini API Key' -AsSecureString
try {
    @{
        'Gemini:ApiKey' = [System.Net.NetworkCredential]::new('', $geminiSecret).Password
    } | ConvertTo-Json -Compress | dotnet user-secrets set --project $projectPath
} finally {
    $geminiSecret.Dispose()
    Remove-Variable geminiSecret
}
dotnet user-secrets set 'Ai:Provider' 'Gemini' --project $projectPath
```

Sau khi xác nhận Free Tier và quota trên AI Studio, cấu hình:

```powershell
dotnet user-secrets set 'Gemini:FreeTierConfirmed' 'true' --project $projectPath
```

Sau đó kết thúc phiên Debug Main hiện có từ IDE, chọn `GameDistributionPlatform (Main)` và nhấn F5 để nạp source mới. Kiểm tra PID 5105/7255 trước khi khởi động, sử dụng Angular 4200 và chỉ một Backend Main.

## F. Provider Selection

AiRegistration chọn duy nhất Gemini hoặc OpenAI từ cấu hình. Gemini là mặc định và sử dụng key riêng. OpenAI implementation vẫn được giữ cho lựa chọn cấu hình tường minh. Hai interface trong request dùng cùng provider instance. Không có fallback từ Gemini sang OpenAI khi lỗi cấu hình, quota hay provider failure. Cấu hình model/provider/dimensions sai được validation lúc startup theo convention AiOptions hiện có.

## G. Gemini Embedding Integration

`GeminiProvider` dùng HttpClientFactory và HTTPS `POST /v1beta/models/{model}:embedContent`. API Key truyền trong header server-side. HTTP client không tự follow redirect và logging HTTP client đã được loại bỏ. Request có CancellationToken, timeout 12 giây và giới hạn kích thước response.

Ingestion truyền `RETRIEVAL_DOCUMENT`, retrieval truyền `RETRIEVAL_QUERY`. Mỗi lần embedContent xử lý một input. [Gemini Embedding API](https://ai.google.dev/api/embeddings).

## H. Embedding Dimensions & Normalization

Yêu cầu chính xác 512 phần tử bằng `outputDimensionality`. Provider kiểm tra kích thước, finite float và vector khác zero trước khi L2 normalization. Dữ liệu lưu mỗi chunk 2048 bytes, phù hợp giới hạn schema hiện có 6144 bytes và dimensions 8–1536. Google đề xuất một số kích thước lớn hơn để đạt chất lượng tốt, 512 được giữ theo yêu cầu dự án và cần xác minh bằng provider thật.

Định danh được lưu trong cột EmbeddingModel hiện có, ví dụ `Gemini:gemini-embedding-001`. Prefix thể hiện provider và phần còn lại là model. Retrieval kiểm tra identity, dimensions và dữ liệu vector hợp lệ. Legacy OpenAI index hoặc index model khác được loại khỏi retrieval cho đến khi reindex. Không tạo migration mới.

## I. Gemini Chat Integration

`POST /v1beta/models/{model}:generateContent` sử dụng grounded system instructions hiện có của GameVault, tách câu hỏi và dữ liệu sources trong user content. Generation yêu cầu JSON schema `answer` và `sourceIds`, một candidate, giới hạn output 700 tokens, không gửi tools, function calling hoặc grounding. Provider kiểm tra finish reason, xử lý safety refusal và parse structured response. [GenerateContent API](https://ai.google.dev/api/generate-content).

## J. Knowledge Base Reuse

Tái sử dụng Published Games, active public categories, verified guides, chunking và ContentHash. KnowledgeCatalog chỉ truy vấn dữ liệu công khai cần thiết. Không index Reviews do người dùng viết, Identity, Orders, Payments, Wallet hay private library. Các mẫu email, JWT, API key và thông tin password dạng assignment được xử lý bởi kiểm tra dữ liệu nhạy cảm hiện có được mở rộng cho Gemini.

## K. Admin Reindex

Endpoint `POST /api/v1/ai/knowledge/reindex` tiếp tục yêu cầu Admin. Chỉ mục giữ giới hạn 192 chunks, mỗi lần chạy có deadline 90 giây, lock một reindex và rate limit hiện có một lần mỗi 5 phút. Pipeline thu thập toàn bộ vector hợp lệ trước khi chỉnh tracked entity và thực hiện một SaveChangesAsync. Lỗi giữa chừng giữ index trước đó. Guide ngoài tập dữ liệu quản lý được bảo toàn. ContentHash, identity và dimensions quyết định reuse.

**Live Reindex: PENDING.** Chỉ chạy sau khi xác minh Main, account Admin, Free Tier và kiểm tra thật hai model. Thực hiện một lần, đối chiếu ContentHash, độ dài vectors, identity, duplicate keys và số chunks.

## L. Knowledge Chunks

Main trước và sau lượt kiểm tra đều có 0 rows. Migration `20261217005432_AddAiKnowledgeChunks` đã nằm trong EF Migration History. Không có vector giả được tạo trên Main.

## M. Semantic Retrieval

Tái sử dụng Cosine Similarity, TopK, threshold và kiểm tra Published/current content. Offline tests chứng minh cách ly giữa OpenAI/Gemini, khác model, vector zero, ranking, idempotency và cập nhật index sau khi đổi provider. Chất lượng retrieval với vector 512 chiều của Gemini thật vẫn PENDING.

## N. LLM Generation

Unit tests xác minh serialization và parsing Gemini response, không gọi provider thật. Context rỗng không gây gọi generateContent. Câu trả lời thật về Strategy, Tiny Tactics, My Library, Free Claim và unsupported question vẫn PENDING.

## O. Citations

RagChatService kiểm tra source IDs, URL, tình trạng Published và giá hiện tại trước khi trả sources được dựng từ dữ liệu Backend. Offline tests bao phủ source IDs ngoài phạm vi, URL giả và dữ liệu đã đổi tại thời điểm trả lời.

## P. Angular Chatbox

Giữ floating button, Dark Theme, dialog, history, responsive và API nội bộ `/api/v1/ai/chat`. Angular không chứa Gemini key hoặc gọi Google trực tiếp. UI có thông báo riêng với lỗi provider credentials, project access, model, quota, timeout, index rỗng và dịch vụ tạm gián đoạn. Câu hỏi vẫn được giữ, loading kết thúc sau lỗi.

## Q. API Errors & Rate Limits

| Tình huống | HTTP/code |
| --- | --- |
| Thiếu key | 503 `ai_not_configured` |
| Chưa có index tương thích | 503 `ai_index_empty` |
| Key bị từ chối | 503 `ai_provider_credentials` |
| Chưa xác nhận Free Tier, hạn chế project / HTTP 403 | 503 `ai_provider_access` |
| Model không khả dụng / HTTP 404 | 503 `ai_provider_model` |
| Provider quota hoặc giới hạn concurrency | 429 `ai_provider_rate_limit` |
| Timeout provider | 504 `ai_provider_timeout` |
| Network/5xx | 502 `ai_provider_unavailable` |
| Response sai cấu trúc | 502 `ai_provider_response` |

GeminiRequestGate giới hạn hai lời gọi provider đồng thời trong Main, chia sẻ cooldown khi nhận HTTP 429 hoặc 503, tôn trọng Retry-After và dùng cooldown 60 giây khi thiếu header. Không có tự retry. Giới hạn RAG hiện có gồm chat theo IP (4/min), toàn ứng dụng (30/hour mặc định) và giới hạn reindex. Quota thực tế vẫn do project Google quyết định.

## R. Backend Tests

| Kiểm tra | Kết quả cuối |
| --- | --- |
| Release build | PASS, 0 errors |
| Infrastructure offline | 162/162 PASS |
| WebApi offline | 355/355 PASS |
| Total Backend offline | 517/517 PASS (+28 so với baseline) |

Tests mới sử dụng mocked HttpMessageHandler và test double, kiểm tra config, key, tier gate, task type, 512 dimensions, normalization, lỗi vector, structured chat, injection instructions, 401/400/403/404/429/5xx, Retry-After, timeout, cancellation, lựa chọn provider, không fallback, index isolation, lỗi reindex và bảo toàn dữ liệu. Test suites đã chạy có filter `Database!=SqlServer`.

Lần build ban đầu dùng `--no-restore` thiếu references NuGet. Đã phục hồi bằng build có restore và build cuối thành công. Restore ghi nhận cảnh báo NU1902/NU1903 của các dependency có sẵn: Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.15, Microsoft.Extensions.Identity.Core 10.0.15 và Microsoft.Bcl.Cryptography 10.0.2. Phase này giữ nguyên package versions. [Advisory Identity EF/Core](https://github.com/advisories/GHSA-47j5-f64q-w7xc), [Advisory Identity Core](https://github.com/advisories/GHSA-fq9x-gv3c-8fxr), [Advisory Bcl.Cryptography](https://github.com/advisories/GHSA-jhxf-6qff-p2jg).

## S. Frontend Tests

TypeScript app/spec và Angular production build PASS. Vitest **257/257 PASS** (+2 so với baseline). Các cảnh báo SCSS budget hiện có ở Store Header (385 bytes) và Game Catalog (86 bytes) vẫn xuất hiện.

## T. Chrome Main E2E

Chrome headless kết nối đúng `http://localhost:4200` và Main đang chạy.

| Kiểm tra | Kết quả |
| --- | --- |
| Store và Categories | HTTP 200, 11/8 |
| Game Detail và Reviews list/summary | HTTP 200 cho cả ba API |
| Chat dialog desktop | Mở/đóng PASS |
| Chat dialog 390 px | Vừa khung, Dark Theme PASS |
| Login page | Form hiển thị PASS |
| JS runtime/console errors | 0 |
| Gemini Embedding/Retrieval/Generation/Citations live | PENDING |

Smoke test thực hiện 0 Chat POST và 0 provider calls. Chrome PID 37568 đã thoát. Backend hiện tại vẫn là phiên Debug cũ chưa nạp Gemini source. Lượt này giữ nguyên để tránh gián đoạn Main trước khi có key.

## U. Existing Feature Regression

Backend và Frontend regression suites PASS. Store và Reviews đã kiểm tra trực tiếp trên Main. Login authenticated, My Library, Wishlist, Notifications, Orders và Admin Dashboard live còn chờ vòng E2E khi có key. Không thay đổi source nghiệp vụ của các module này.

## V. Main Database Preservation

Đã dùng truy vấn read-only xác minh instance, DB name và migration history. Fingerprint gồm row count và SHA-256 của 24 bảng (Identity, catalog, orders, payment, library, wishlist, notification, wallet, review, lịch sử migration) trùng khớp trước và sau. Bảng AI được kiểm tra riêng, vẫn 0 rows. Không mở SQL Server live test, không ghi Main và không apply migration.

## W. Git Safety

HEAD giữ nguyên, staging trống, `git diff --check` và `git diff --cached --check` đạt. Năm file IDE cache dirty cùng các thay đổi Phase 16 có sẵn được bảo toàn. Không thêm package, không chỉnh cấu hình cổng, không stage, reset, clean, stash, commit hoặc push.

## X. Files Created/Modified

| File | Thay đổi Phase 16.3 |
| --- | --- |
| Application/Ai/AiContracts.cs | EmbeddingTask cho Document/Query |
| Application/Ai/AiOptions.cs | Provider, identity, validation, xác nhận tier |
| Infrastructure/Ai/GeminiProvider.cs | REST provider và quota cooldown/concurrency |
| Infrastructure/Ai/OpenAiProvider.cs | Giữ implementation, dùng chung grounded prompt/schema, interface task mới |
| Infrastructure/Ai/KnowledgeIngestionService.cs | Provider identity, vector validation, atomic staging, managed source scope |
| Infrastructure/Ai/KnowledgeRetrievalService.cs | Lọc provider/model/dimensions/vector |
| Infrastructure/Ai/KnowledgeVectors.cs | Kiểm tra vector binary hợp lệ |
| Infrastructure/Ai/RagChatService.cs | Mở rộng kiểm tra sensitive input |
| WebApi/Hosting/AiRegistration.cs | Cấu hình/DI chọn đúng provider |
| WebApi.Tests/Ai/GeminiProviderTests.cs | Tests Gemini REST |
| WebApi.Tests/Ai/AiEndpointTests.cs | Tests DI và key isolation |
| WebApi.Tests/Ai/OpenAiProviderTests.cs | Điều chỉnh signature theo contract mới |
| WebApi.Tests/Ai/RagPipelineTests.cs | Tests task, isolation, reindex safety |
| frontend/src/app/features/ai/ai-chatbox.ts | Messages cho Gemini provider errors |
| frontend/src/app/features/ai/ai-chatbox.spec.ts | Test messages mới |
| docs/phase-16.3-gemini-free-tier-rag.md | Báo cáo |

Các đường dẫn backend trong bảng tương ứng theo project hiện có dưới `backend/src` hoặc `backend/tests`.

## Y. Remaining Blockers

Gemini API Key bị thiếu. Xác nhận project Free Tier và quota, kiểm tra live embedContent trả chính xác 512 finite values, kiểm tra generateContent với structured output, rồi thực hiện Admin Reindex một lần. Sau đó xác minh retrieval và citations thật trên Chrome Main. Chủ dự án cần nạp bản Backend mới bằng phiên Debug duy nhất sau khi hoàn tất cấu hình. Cảnh báo dependency hiện có được ghi nhận trong phần R.

## Z. Final Acceptance

**IMPLEMENTED – GEMINI API KEY PENDING**

Source integration, automated regression và public Chrome Main smoke đã hoàn tất. Main vẫn hoạt động ở 4200/5105/7255, Backend PID 34516 và Angular PID 21604. Không dừng tiến trình Main nào. Live Gemini RAG vẫn PENDING.

## Giải thích cho sinh viên

1. **Gemini API** cho phép Backend gửi yêu cầu qua HTTPS để tạo vector Embedding hoặc văn bản từ mô hình Gemini.
2. **Free Tier** phù hợp với dự án nhỏ có giới hạn quota. Paid Tier có hạn mức và chi phí khác. Cần kiểm tra quyền của project trên AI Studio.
3. **Embedding Model và Chat Model** làm hai nhiệm vụ khác nhau. Embedding biểu diễn ý nghĩa dưới dạng số để tìm tài liệu phù hợp. Chat Model sử dụng tài liệu và câu hỏi để sinh câu trả lời.
4. **Model identity** bảo đảm các vector được so sánh trong cùng không gian ngữ nghĩa. OpenAI và Gemini có không gian riêng dù cùng số chiều.
5. **Cosine Similarity** đo độ giống nhau dựa trên hướng hai vector. Kết quả càng gần 1 thì hướng càng giống nhau.
6. **Admin Reindex** tạo hoặc cập nhật vector từ dữ liệu công khai trong SQL Server khi nội dung hoặc model thay đổi.
7. **RETRIEVAL_DOCUMENT và RETRIEVAL_QUERY** giúp embedding model tối ưu hai loại input cho mục đích tìm kiếm.
8. **API Key** nằm phía Backend để trình duyệt không thể đọc key và sử dụng quota của project.
9. **Citations** giúp người sử dụng kiểm tra câu trả lời theo nguồn. Backend ánh xạ ID đã truy xuất sang đường dẫn có thật.
10. **Quota** được kiểm soát bằng rate limiting, giới hạn concurrency, số chunk tối đa, reuse theo ContentHash, output token budget và cooldown Retry-After. Khi quota bị từ chối, ứng dụng dừng lượt gọi và hiển thị lỗi phù hợp.
