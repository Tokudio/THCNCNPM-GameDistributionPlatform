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

