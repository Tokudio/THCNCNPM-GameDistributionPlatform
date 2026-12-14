# Hướng dẫn Build, Run và Deployment

## Local Development

Cần .NET SDK 10, Node.js 22.12+ nếu dùng nhánh Node 22, npm 11.21.1 và SQL Server đã có catalog Development với đúng schema. Dùng Windows PowerShell 5.1 trở lên cho scripts local và ODBC `sqlcmd` nếu làm việc với scripts database.

Để chạy ứng dụng trên Main, chọn **GameDistributionPlatform (Main)** trong VS Code rồi nhấn **F5**. Profile xác minh `GameDistributionPlatformDb` trước khi nhận traffic, dùng HTTP `5105` và HTTPS `7255`, bỏ qua startup seeding và tắt Wallet. Swagger chỉ bật ở Development. Nếu chạy qua terminal, dùng lệnh sau từ thư mục gốc.

```powershell
dotnet restore backend/GameDistributionPlatform.sln
dotnet dev-certs https --check --trust
dotnet run --project backend/src/GameDistributionPlatform.WebApi/GameDistributionPlatform.WebApi.csproj --launch-profile "GameDistributionPlatform (Main)"
```

Nếu cần tạo hoặc trust development certificate, dùng `dotnet dev-certs https --trust` dưới tài khoản local tương ứng. Mở terminal khác từ repo root để chạy Angular.

```powershell
Set-Location frontend
npm ci
npm start
```

Mở `http://localhost:4200/store`. Dev proxy chuyển tiếp `/api/**` tới `http://localhost:5105`. Production bundle dùng cùng origin bằng URL tương đối. [Launch profiles](../backend/src/GameDistributionPlatform.WebApi/Properties/launchSettings.json) · [Angular proxy](../frontend/proxy.conf.json).

Main dùng JWT signing key từ cấu hình local nếu có. Khi chưa có key, Web API tạo key trong bộ nhớ của tiến trình. Hãy đăng nhập lại sau khi khởi động một tiến trình dùng key tạm mới.

Nếu chạy Web API riêng với profile `http` hoặc `https`, cấu hình `ConnectionStrings:DefaultConnection`, `Jwt:SigningKey` và các biến cần thiết cho catalog Development qua User Secrets hoặc environment variables. Key phải đáp ứng validation Base64 ≥ 32 bytes sau giải mã. Các profile Development riêng dùng seeder cho roles, categories và BootstrapAdmin nếu được cấu hình. [Chuẩn bị schema Development](database.md)

## Local Published Demo

[build.ps1](../deploy/local/build.ps1) tạo Angular Production Build, .NET Release Publish và bản local riêng tại `artifacts/local-demo/<release-id>/app`. Bản publish chứa marker, Angular trong `wwwroot` và ZIP mẫu trong `DemoPackages`. Có thể chọn release qua `-AppPath` khi chạy [run.ps1](../deploy/local/run.ps1). Port mặc định `7443` và có thể đổi bằng `-Port`. Kestrel lắng nghe HTTPS loopback với host `localhost`.

| Mode | Hành vi |
|---|---|
| Verify | Phục vụ Angular và SPA fallback. Database-dependent controllers bị chặn sau bước định tuyến/phân quyền. `/health/live` trả `200`, `/health/ready` trả `503`. |
| Demo | Nhận `ConnectionStrings__LocalDemo` tới đúng `GameDistributionPlatform_Demo` qua SQL Server local Shared Memory. Startup kiểm tra database thực tế và migration history, bỏ qua seed. Hai probes trả `200` khi SQL Server sẵn sàng. |

Cấp JWT key cho tiến trình theo [runbook Local Deployment](phase-11.3.md). Ví dụ chạy Verify Mode từ repo root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\build.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\run.ps1 -VerifyOnly -Port 7443
```

Chạy smoke ở terminal khác. Nếu dùng Demo Mode với catalog đã được chuẩn bị và cấp connection string, dùng cùng lệnh run và smoke bỏ `-VerifyOnly`. Khi restart, dừng đúng process, giữ `-AppPath`, port và cấu hình được duyệt.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\smoke-test.ps1 -VerifyOnly -Port 7443
curl.exe -i https://localhost:7443/health/live
curl.exe -i https://localhost:7443/health/ready
```

## Demo Database, Bootstrap và Recovery

Runner đã có các action `Create`, `Migrate`, `Verify` và `Backup`. Hành động ghi cần xác nhận catalog và quyền riêng. Trên database Demo hiện hữu, dùng Verify để kiểm tra đúng đích, migration records và fingerprint. CLI `DemoBootstrap` tạo Admin qua Identity theo quy trình đã được phê duyệt. Dữ liệu catalog, tài khoản User, Orders và Ownership mẫu đi qua API. Gói Download cần mapping lấy GameId thật do API trả về.

Full backup Demo dùng `COPY_ONLY` và `CHECKSUM` ngoài repo. Restore rehearsal dùng catalog riêng. Khôi phục và chuyển đích runtime là hai quyết định vận hành riêng. Bằng chứng Phase 11.4 gồm backup trước checkout, restore vào RestoreCheck và Chrome E2E trên bản publish. [Database runbook và kết quả](phase-11.4.md) · [Database runner](../deploy/database/Invoke-DemoDatabase.ps1) · [Restore guide](../deploy/database/restore-demo-guide.md).

## CI và thiết kế CD

`.github/workflows/ci.yml` có Backend restore/build/test và Angular install/type-check/build/bundle-check/test. CI mặc định dùng SQLite/TestServer và loại SQL Server Live. Local validation của Phase 11.5 đã chạy thực tế. **Remote GitHub Actions Execution — NOT EXECUTED.**

Thiết kế CD dùng artifact có version, commit SHA, checksum và approval riêng cho Staging/Production. Kiểm tra backup, migrations, health sau rollout và khả năng tương thích khi rollback. Phase 11.5 triển khai CI và Health, còn public deploy chưa thực hiện. [CI workflow](../.github/workflows/ci.yml) · [CI, approval và rollback](phase-11.5.md).

## Security theo môi trường

- Giữ signing key và credentials ngoài source/artifact. Staging/Production dùng database riêng với encrypted SQL connection và certificate validation. Cấu hình `AllowedHosts` cụ thể và chỉ tin forwarded headers từ proxies/networks đã duyệt.
- Local Demo bind loopback và giữ ZIP trong `DemoPackages`. Ngoại lệ certificate SQL local, nếu được phép, chỉ áp dụng cho kết nối local đã xác minh. HTTPS certificate của browser được quản lý riêng.
- Staging/Production tắt Mock Payment và Demo ZIP mapping. Giới hạn quyền truy cập Health tại ingress trước khi cung cấp dịch vụ công khai.

[Environment Security](phase-11.2.md) · [Security guide](security.md).

## Troubleshooting

| Triệu chứng | Cách kiểm tra |
|---|---|
| Thiếu .NET SDK | Chạy `dotnet --list-sdks`, xác nhận có SDK 10 phù hợp `net10.0`. |
| Node/npm không tương thích | Kiểm tra `node --version`, `npm --version` và `packageManager`. Chạy `npm ci` ở `frontend` khi chuẩn bị build. |
| SQL Server connection failed | Kiểm tra service, database name, quyền Windows/SQL, encryption, certificate và biến kết nối theo đúng mode. Demo phải là SQL Server local và đúng catalog. |
| JWT configuration invalid | Kiểm tra biến cấu hình có mặt trong đúng tiến trình, key Base64 hợp lệ, đủ 32 bytes và expiry dương. Giữ giá trị khỏi logs. |
| Certificate not trusted | Phân biệt chứng chỉ Kestrel localhost và chứng chỉ SQL Server. Kiểm tra trust dưới đúng Windows account. |
| Port already in use | Xác minh PID đang listen trước khi dừng hoặc chọn port mới. Run và Smoke phải dùng cùng port. |
| Refresh route Angular trả 404 | Xác minh ứng dụng chạy đúng bản publish, route nằm trong SPA fallback và static index tồn tại. |
| API trả HTML thay JSON | Kiểm tra origin, proxy target và đường dẫn `/api/v1/...`. API routing phải tách khỏi SPA fallback. |
| Readiness trả 503 | Verify Mode trả 503 theo thiết kế. Demo Mode cần chứng minh connection hoạt động, rồi xem readiness log và trạng thái SQL Server. |
| Migration mismatch | Xác minh lại catalog, history và schema fingerprint. Đối chiếu migration đã review trước khi sửa hoặc chạy bất kỳ migration nào. |
| Demo ZIP unavailable | Xác minh Ownership, mapping GameId, basename đúng, file ngoài `wwwroot`, ZIP hợp lệ và ≤ 8 MiB. |
