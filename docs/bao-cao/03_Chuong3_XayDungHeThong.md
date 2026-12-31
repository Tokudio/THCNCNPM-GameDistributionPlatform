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
