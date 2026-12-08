# Phase 11.3 — Local Deployment và Release Packaging

Bản Local Release chạy trên Windows 11 bằng một Kestrel host. Browser tải Angular và gọi `/api/v1` qua cùng địa chỉ HTTPS localhost. Node/npm chỉ cần ở bước build. Bản đã publish chạy ngoài IDE.

~~~text
Chrome → https://localhost:7443 → Kestrel .NET 10
                                  ├─ wwwroot → Angular browser files
                                  ├─ /api/v1 → JWT, Store, Orders, Library, Admin
                                  └─ DemoPackages → ZIP riêng, qua API có kiểm quyền

Demo mode → SQL Server local → GameDistributionPlatform_Demo
Verify mode → chỉ kiểm chứng artifact, không kết nối SQL Server
~~~

## Toolchain, build và publish

Cần Windows PowerShell 5.1 trở lên, .NET 10 SDK để build và kiểm tra HTTPS development certificate, ASP.NET Core 10 runtime cho bản framework-dependent, Node tương thích Angular 21 và npm.

Chạy tại root. Nếu chưa có dependencies Angular của repo, chạy `npm ci` trong `frontend` trước.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\build.ps1
~~~

Script chạy Angular production build, `dotnet build -c Release` và `dotnet publish -c Release --self-contained false`. Artifact Release dùng runtime đã cài và không dùng Debug build. Script tìm browser output từ `index.html` trong thư mục build riêng rồi copy JS/CSS/assets. Build từ chối source maps, ZIP hoặc file secrets trong browser output, và kiểm tra các mẫu cấu hình secret/endpoint Development trong JS/CSS/HTML.

~~~text
artifacts/
  build/local-demo-<release-id>/    Angular output và .NET intermediate build
  local-demo/
    latest.txt                     Release ID của gói hoàn tất gần nhất
    <release-id>/app/
      local-demo.release
      GameDistributionPlatform.WebApi.dll
      GameDistributionPlatform.WebApi.runtimeconfig.json
      appsettings.json
      wwwroot/
        index.html
        main-<hash>.js
        styles-<hash>.css
        assets/
      DemoPackages/demo-signal-path.zip
~~~

Mỗi build dùng thư mục version riêng. `latest.txt` chỉ cập nhật sau khi gói hoàn tất. Có thể giữ artifact cũ và chọn lại bằng `run.ps1 -AppPath <thư-mục-app>`. Gói demo bỏ `appsettings.Development.json` và không nhúng User Secrets ID vào WebApi assembly. Nó không mang theo key, file backup hoặc IDE cache. Toàn bộ `artifacts/` bị Git ignore.

## Static hosting và SPA fallback

Do Angular được copy sau publish, Kestrel phục vụ file trực tiếp từ `wwwroot` bằng `UseStaticFiles`. SPA fallback trả `index.html` cho GET/HEAD tại root và các nhánh Angular hiện có như `/store`, `/library`, `/checkout` và `/admin`. Nếu bổ sung route gốc Angular, cập nhật danh sách fallback tương ứng.

`/api/**` nằm ngoài static hosting và fallback. Asset thiếu và API chưa đăng ký trả 404. API thiếu JWT vẫn trả 401. `index.html` và assets không có hash dùng `no-cache` để revalidate. JS/CSS có hash dùng `immutable` với max-age một năm. API giữ `no-store`. CSP enforcement cho Angular chưa được bật.

## HTTPS và cấu hình ngoài repository

Chỉ khởi động gói khi chỉ rõ mode `Demo` hoặc `Verify`. Cả hai dùng Development với Kestrel HTTPS trực tiếp, bind `localhost` trên IPv4/IPv6 loopback và không nhận forwarding. Port mặc định là `7443`. `run.ps1` báo lỗi nếu port đang bận và không dừng tiến trình khác.

Script dùng `dotnet dev-certs https --check --trust` để kiểm tra certificate. Nếu không có, kiểm tra và tạo/trust bằng tay sau khi được phê duyệt. Không chạy qua HTTP hoặc bỏ kiểm tra certificate khi gặp lỗi.

~~~powershell
dotnet dev-certs https --check --trust
# Chỉ người vận hành thực hiện sau khi được phê duyệt nếu cần tạo/trust certificate.
dotnet dev-certs https --trust
~~~

Cấp JWT signing key ngoài repo qua `Jwt__SigningKey` trong tiến trình chạy. Key vẫn phải là Base64 của ít nhất 32 bytes. Không ghi key vào script, file cấu hình hoặc tài liệu. Các khóa issuer/audience/expiry có thể cấu hình theo Phase 11.2.

### Kiểm tra artifact khi chưa có database

Terminal 1, sau khi cấp key cho tiến trình PowerShell.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\run.ps1 -VerifyOnly
~~~

Mở `https://localhost:7443`, thử `/login`, `/register`, refresh và Back/Forward. Trong Verify, endpoint cần database trả `503 ProblemDetails`; request guest tới endpoint được bảo vệ vẫn nhận challenge `401`. Mode này không cấu hình connection string SQL Server, seed hoặc cấp Ownership.

Terminal 2 chạy smoke.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\deploy\local\smoke-test.ps1 -VerifyOnly
~~~

### Demo đầy đủ sau khi database được phê duyệt

Cấp `ConnectionStrings__LocalDemo` ngoài repository cho SQL Server local với đúng catalog `GameDistributionPlatform_Demo`. Kết nối dùng Shared Memory. Ví dụ cấu hình chỉ dùng Windows Authentication.

~~~text
Server=lpc:.;Initial Catalog=GameDistributionPlatform_Demo;Integrated Security=True;Encrypt=True;TrustServerCertificate=False
~~~

Kestrel xác minh database thực tế, máy SQL và migration history qua truy vấn chỉ đọc trước khi nhận request. Khởi động không tự tạo database, migrate, seed, bootstrap Admin hoặc fallback sang Development/Testing. Database cần được chuẩn bị cùng roles và dữ liệu demo theo bước được phê duyệt riêng.

Cấp mapping khi có GUID game demo đã chuẩn bị. Giá trị là basename ZIP đã đóng gói.

~~~text
GameDownloads__Packages__<guid-game-demo>=demo-signal-path.zip
~~~

Sau đó chạy `run.ps1` và `smoke-test.ps1` không có `-VerifyOnly`. Smoke chỉ đọc. Có thể cấp `GDP_DEMO_SMOKE_USER_TOKEN` của User không phải Admin cho tiến trình smoke để kiểm tra 403. Token cần lấy từ phiên được phép trên Demo Database và không ghi vào file. Checkout/Free Claim và tải game đã sở hữu chỉ diễn tập khi database demo đã được chuẩn bị.

## Secure Download

Build copy đúng ZIP mẫu từ WebApi sang `DemoPackages`, ngoài `wwwroot`, rồi so SHA-256 và kiểm tra ZIP có entries. Static host không phục vụ ZIP. Direct URL tới package trả 404. Download API vẫn yêu cầu JWT, Ownership, mapping được phép, path validation và giới hạn 8 MiB. Mapping demo vẫn tắt ở Production/Staging.

## Restart, troubleshooting và recovery

| Triệu chứng | Cách xử lý |
|---|---|
| Thiếu package hoặc Angular files | Chạy lại `build.ps1`, kiểm tra thư mục `app` có marker và `wwwroot/index.html`. |
| Port đang bận | Dừng đúng cửa sổ demo bằng Ctrl+C hoặc chọn cùng một `-Port` mới cho run và smoke. |
| Browser báo lỗi HTTPS | Dùng hostname `localhost` và kiểm tra certificate được trust dưới tài khoản đang chạy. |
| API 503 trong Verify | Static hosting hoạt động, nhưng thao tác dữ liệu demo đang bị chặn. |
| Demo startup báo BLOCKED | Xác minh connection string, Windows Authentication, SQL Server local, database, schema và migration history được duyệt. |

Dừng bằng Ctrl+C và chạy lại cùng lệnh, port và biến môi trường. Để quay lại binary trước đó, chạy artifact version đã kiểm tra qua `-AppPath`. Binary rollback không khôi phục dữ liệu. Backup/restore, migration và dữ liệu ban đầu thuộc Step 11.4 hoặc thao tác vận hành được phê duyệt riêng.

## Phạm vi xác minh

Local Release phục vụ demo loopback. Public Hosting, reverse proxy, certificate public, CSP enforcement, payment provider thật và private storage Production chưa được triển khai ở bước này. Full Functional Demo cần SQL Server Demo Database đã được phê duyệt.

Kết quả ngày 04/12/2026.

| Kiểm tra | Kết quả |
|---|---|
| Angular production build, TypeScript app/spec | Pass |
| .NET Release Build và framework-dependent publish | Pass, build 0 warnings và 0 errors |
| Published HTTPS, loopback, smoke và restart | Pass trong Verify mode |
| Chrome HTTPS, Back/Forward, refresh và Library guest guard | Pass trong Verify mode |
| Infrastructure | 109 passed |
| WebApi | 190 passed, gồm 20 ca mới |
| Angular Vitest | 124 passed |
| SQL Server Live trên database Testing riêng | 15 passed |
| Tổng regression | 438 passed |
| E2E phụ thuộc Demo Database | BLOCKED, chưa có database demo |

SQL Server Live giữ migration history và schema fingerprint trước/sau. Fixture đã dọn dữ liệu theo ID của từng kịch bản. Trong artifact smoke, catalog báo 503 có chủ đích, unknown API và direct ZIP trả 404, còn download thiếu JWT trả 401.
