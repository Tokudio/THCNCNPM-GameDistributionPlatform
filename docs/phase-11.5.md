# Phase 11.5 — Continuous Integration, Health Checks và Release Safety

Phase này tự động hóa build và tests, thêm probe cho Web API và chuẩn bị quy trình phê duyệt release. **Remote GitHub Actions Execution — NOT EXECUTED. Public Deployment — NOT EXECUTED. External Monitoring — NOT CONFIGURED.**

## 1. GitHub Actions CI

[CI workflow](../.github/workflows/ci.yml) chạy khi push lên `main`, khi Pull Request nhắm vào `main` và khi chạy thủ công bằng `workflow_dispatch`. Hai job Backend và Frontend độc lập trên GitHub-hosted `ubuntu-24.04`. Quyền của workflow là `contents: read`. Checkout đặt `persist-credentials: false`. Pull Request dùng sự kiện `pull_request`. CI thường chỉ cần mã nguồn và dependencies từ registry công khai.

| Công cụ | Cấu hình |
|---|---|
| Checkout | `actions/checkout` v7.0.1 |
| .NET SDK | `actions/setup-dotnet` v6.1.0, `10.0.x`, kênh GA |
| Node.js | `actions/setup-node` v7.2.0, Node.js 22 |
| npm | `11.21.1`, khớp trường `packageManager` |
| Frontend lockfile | Angular Core 21.2.25, Angular CLI 21.2.29, TypeScript 5.9.3, Vitest 4.1.12 |

Ba action được pin bằng full commit SHA đối chiếu với release tag của repository chính thức. Angular 21 hỗ trợ Node.js 22 từ 22.12. [Checkout v7.0.1](https://github.com/actions/checkout/releases/tag/v7.0.1), [Setup .NET v6.1.0](https://github.com/actions/setup-dotnet/releases/tag/v6.1.0), [Setup Node v7.2.0](https://github.com/actions/setup-node/releases/tag/v7.2.0), [Angular compatibility](https://angular.dev/reference/versions), [Ubuntu runner image](https://github.com/actions/runner-images/blob/main/images/ubuntu/Ubuntu2404-Readme.md).

### Backend

Job restore NuGet, build solution Release, chạy Infrastructure và WebApi Integration Tests. Fixtures mặc định dùng SQLite in-memory và TestServer. `GDP_SQLSERVER_LIVE_TESTS=0` và `Database!=SqlServer` giữ suite local ngoài workflow. Test failures làm job fail. TRX nằm trong thư mục tạm của runner. Job summary chỉ ghi số Passed, Failed và Total.

NuGet audit giữ cấu hình mặc định trong CI. Nếu gặp `NU1900`, xem khả năng truy cập nguồn advisories và chạy lại restore có audit. Đọc mã và nội dung của cảnh báo advisory thực tế để xử lý đúng package. Lần restore kiểm tra kết nối trong Phase 11.5 đã chạy với audit bật và không báo warning.

SQL Server Live là suite opt-in dành cho runner cô lập đã được phê duyệt. Fixture hiện có kiểm tra instance, Shared Memory, catalog `GameDistributionPlatform_Test`, schema và dữ liệu trống. Khi chạy trên máy local, xác minh Testing trước và sau suite. Một job SQL Server Live riêng trong tương lai cần runner và catalog đã xác minh, quyết định phê duyệt và cơ chế cấu hình riêng.

### Frontend

Job dùng `npm ci` để cài đúng `frontend/package-lock.json`, chạy TypeScript checks cho app và specs, build Angular Production với source maps tắt, kiểm tra thư mục browser và chạy Vitest một lần. Cài đặt npm global chỉ chọn phiên bản công cụ.

## 2. Artifact Security

Workflow chỉ tạo outputs trong runner và công bố số liệu tổng hợp trong Job Summary. [Bundle checker](../deploy/ci/check-browser-bundle.mjs) từ chối file source map, ZIP, files database, cấu hình credentials và symlinks trong browser output. Scanner kiểm tra các marker cấu hình SQL/JWT, loopback development URLs và source map references trong file văn bản của bundle. Đây là kiểm tra cho các mẫu đã định nghĩa. Review artifact và kiểm tra secrets vẫn là bước release riêng.

| Loại artifact | Phạm vi |
|---|---|
| Local Demo | Angular + Web API + marker Local Demo và ZIP mẫu ngoài `wwwroot`. Chỉ phục vụ localhost. |
| Generic release | Đề xuất đóng gói immutable sau khi hai job CI của cùng commit đều pass. Lưu commit SHA, release version và checksum. |
| Production deployment | Dùng output đã duyệt, allowlist rõ ràng và cấu hình cấp ngoài artifact. Loại Development settings, Demo marker, Demo ZIP, source maps, backup, database files, cache, User Secrets và test fixtures. |

Nếu sau này cần upload kết quả test hoặc binary, chọn đường dẫn cụ thể, loại nội dung nhạy cảm trước khi upload và cấu hình retention phù hợp với nhu cầu review. Chỉ promote artifact đã qua cả hai job, với SHA khớp commit được phê duyệt. [GitHub Actions secure use](https://docs.github.com/en/actions/reference/security/secure-use).

## 3. Health Checks và SQL Server

| Endpoint | Healthy | Khi database lỗi hoặc bị tắt |
|---|---|---|
| `GET /health/live` | `200 Healthy` | `200 Healthy` nếu tiến trình vẫn phục vụ HTTP |
| `GET /health/ready` | `200 Healthy` | `503 Unhealthy` |

[HealthEndpoints.cs](../backend/src/GameDistributionPlatform.WebApi/Hosting/HealthEndpoints.cs) dùng Health Checks của ASP.NET Core. Liveness không chạy dependency checks. Readiness dùng kết nối được cấu hình cho `AppDbContext`, chạy `SELECT 1` và đóng kết nối nếu probe đã mở. Deadline của check là 3 giây, command timeout là 2 giây và cancellation token được truyền vào mở kết nối và chạy command. Verify Mode đăng ký kết quả unavailable mà không mở kết nối. Kiểm tra schema, migrations và quyền nghiệp vụ thuộc các bước startup hoặc release gate hiện có. Probe chỉ xác minh connectivity.

Response plaintext chỉ có trạng thái `Healthy` hoặc `Unhealthy` và có `Cache-Control: no-store`. Route chạy sau HTTPS, host filtering và trước JWT lookup vốn có thể truy vấn Identity. Local Demo dành riêng `/health` khỏi static file handling. Business routes tiếp tục đi qua rate limiting, JWT và Authorization.

Local Demo chỉ dùng loopback. Staging/Production nên giới hạn hai đường dẫn tại trusted ingress để monitoring và load balancer dùng được. Giữ Host allowlist, TLS và Trusted Reverse Proxy theo [Phase 11.2](phase-11.2.md). Cấu hình startup sai vẫn fail startup. [ASP.NET Core Health Checks](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-10.0), [ASP.NET Core routing](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/routing?view=aspnetcore-10.0#short-circuit-middleware-after-routing).

## 4. Logging, Error Diagnostics và Metrics

Log level mặc định là `Information` cho ứng dụng và `Warning` cho ASP.NET Core. Cấu hình Staging/Production giữ filter lọc log EF và JWT provider đã có. API tiếp tục ghi `ApiRequestFailed` với status, loại lỗi và `traceId` trong luồng xử lý lỗi. Login failure ghi thông báo chung. Rate limit trả `429`, `Retry-After` và `traceId`. Readiness dùng log có sẵn của Health Checks với mô tả lỗi đã lọc. Provider exceptions và connection strings nằm ngoài response và log probe. Giữ cấu hình logging loại raw JWT, Authorization header, mật khẩu, signing key, SQL credentials và dữ liệu thanh toán.

| Tín hiệu | Nguồn có thể dùng |
|---|---|
| Request count, 5xx, request duration | Số mẫu và phân phối của `http.server.request.duration`, nhóm theo status và route template. Tách health probes khỏi thống kê lỗi nghiệp vụ. |
| HTTP 429 | Status metrics và meter `Microsoft.AspNetCore.RateLimiting`. |
| Readiness và DB connectivity | Tỷ lệ 503 từ probe, log generic của Health Checks, rồi đối chiếu trạng thái SQL Server và kết nối qua kênh vận hành. |
| Checkout conflicts | Theo dõi HTTP 409 và `traceId` ở nhóm endpoint Orders. |
| SQL deadlocks | Đọc `xml_deadlock_report` từ SQL Server `system_health` theo quyền vận hành đã duyệt. |

Khi gặp 5xx, đối chiếu `traceId` của ProblemDetails với log. Khi chỉ readiness liên tục trả 503, xác minh instance, trạng thái catalog, credential/certificate từ nguồn cấu hình đã cấp và tình trạng SQL Server. Khi nhận 429, dùng `Retry-After` để xác định thời gian chờ. **External Monitoring — NOT CONFIGURED.** Dữ liệu hiện có sẵn từ built-in meters và logs, cần collector và dashboard riêng nếu được duyệt. [ASP.NET Core HTTP metrics](https://learn.microsoft.com/en-us/aspnet/core/metrics/http?view=aspnetcore-10.0), [SQL Server deadlock guide](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-deadlocks-guide?view=sql-server-ver16).

## 5. Quy trình release và rollback

1. Reviewer phê duyệt commit. CI hoàn thành trên commit đó và xác định release version, commit SHA, checksum, danh sách thay đổi và migration cần áp dụng.
2. Chuẩn bị Staging riêng với secrets cấp từ môi trường. Xác minh TLS, Host/Proxy allowlists, phân quyền runtime, SQL Server được vá và khả năng restore backup. Backup và thao tác migration cần phê duyệt riêng. Đối chiếu schema trước khi deploy.
3. Người vận hành phê duyệt deploy Staging. Chạy liveness, readiness, API/SPA smoke và kiểm tra JWT, Authorization, Rate Limiting và Download theo cấu hình môi trường. Đối chiếu logs và metrics.
4. Production cần manual approval riêng khi Staging đạt. Dùng đúng artifact/checksum đã duyệt, giới hạn quyền theo môi trường và kiểm tra probe sau rollout. Dùng required reviewers hoặc cơ chế phê duyệt vận hành được duyệt tùy gói GitHub.
5. Khi rollback, xác minh schema còn tương thích rồi đưa artifact trước đã xác minh trở lại. Nếu có thay đổi schema/dữ liệu, dừng rollout và thực hiện recovery theo kế hoạch backup đã duyệt. Giữ bằng chứng và kết quả health sau khi phục hồi.

Signing key, credential và deployment identity cấp riêng theo môi trường qua secret store hoặc biến tiến trình do operator quản lý. Staging/Production dùng database riêng và Mock Payment bị tắt theo cấu hình hiện có. CD, GitHub Environments, Production Secrets, ingress công khai và hạ tầng collector thuộc bước phê duyệt riêng. [GitHub deployment environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments).

## 6. Local Verification

Chạy từ repo root bằng Windows PowerShell. Sau khi publish mới, dùng `-AppPath` để chỉ định artifact cần thử. Ví dụ bên dưới dùng Verify Mode và yêu cầu cấp `Jwt__SigningKey` cho tiến trình qua nguồn local được phép. Demo mode dùng đúng `ConnectionStrings__LocalDemo` theo [Phase 11.4](phase-11.4.md).

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\build.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\run.ps1 -VerifyOnly -Port 7455
# Chạy smoke từ terminal khác khi server đang hoạt động.
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\smoke-test.ps1 -VerifyOnly -Port 7455
```

Ngày 05/12/2026 đã tạo artifact mới `20261205T011852Z-2a4ed1ae` và xác minh HTTPS trên `::1` và `127.0.0.1` tại cổng 7455. Smoke kiểm tra Health, routing API/SPA cùng origin, static ZIP không phục vụ công khai và guest nhận 401 ở các API được bảo vệ. Phase 11.5 dùng request đọc trên bản Demo. Kiểm thử Mock Payment, Rate Limiting, role và Download Ownership dùng các regression fixtures. Published checkout và download E2E sử dụng bằng chứng Phase 11.4.2.

| Mode | Liveness | Readiness |
|---|---|---|
| Verify | 200 Healthy | 503 Unhealthy |
| Demo kết nối SQL Server local | 200 Healthy | 200 Healthy |

Hai mode đã dừng sau smoke. Script build cập nhật con trỏ `artifacts/local-demo/latest.txt` tới artifact mới. Bản Phase 11.4.2 vẫn ở đường dẫn release cũ. Kết nối SQL Server cho lần smoke dùng ngoại lệ certificate local của Phase 11.4.2, phạm vi Shared Memory và encryption vẫn bật. Lỗi kết nối và timeout được mô phỏng trong integration fixtures.

## 7. Kết quả regression và giới hạn

| Kiểm tra | Kết quả thực tế |
|---|---:|
| .NET Release Build và Local Demo Publish | PASS |
| Infrastructure | 119 passed |
| WebApi Integration | 197 passed, gồm 7 cases Health mới |
| Angular Production Build, TypeScript App/Spec, bundle checker | PASS |
| Angular Vitest | 124 passed |
| SQL Server Live | 15 passed trên Testing |
| **Tổng automated tests** | **455 passed** |

`actionlint` 1.7.12 kiểm tra YAML, jobs, steps và expressions thành công. Python Job Summary tạo đúng số liệu từ hai TRX thực tế. TypeScript, build, Vitest và bundle checker chạy trên một bản sao cục bộ được cài bằng `npm ci`.

Audit cuối đối chiếu bốn catalog và xác nhận fingerprint, migration history, database options và số dòng tổng hợp khớp baseline. SQL Server Live fixture đã dọn về 15 bảng nghiệp vụ trống. Backup hiện hữu có SHA-256 khớp Phase 11.4.2. GitHub-hosted execution, public ingress và Production runtime cần lần kiểm tra riêng. SQL Server local vẫn giữ phiên bản hiện tại. Backup Demo hiện hữu là snapshot trước checkout. Checkpoint sau checkout có thể được phê duyệt như thao tác vận hành riêng.
