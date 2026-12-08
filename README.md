# GameDistributionPlatform

GameDistributionPlatform là đồ án xây dựng nền tảng phân phối game số ở phạm vi MVP. Dự án trình diễn luồng từ tìm game, đặt đơn và Mock Payment đến cấp Ownership, My Library và tải gói ZIP được bảo vệ. Backend tổ chức theo Clean Architecture, còn Angular phục vụ giao diện Store và Admin.

## Chức năng theo vai trò

| Vai trò | Chức năng |
|---|---|
| Guest | Xem Store, tìm và lọc game đã Published, xem Game Detail và đăng ký tài khoản. |
| User | Đăng nhập, xem Profile và đăng xuất. Mua game qua Mock Payment trong Demo, Free Claim, mở My Library và tải Demo ZIP khi có Ownership. |
| Admin | Xem Dashboard, tạo và sửa Game, quản lý trạng thái Draft/Published/Archived, quản lý Categories, tra cứu Orders và thay đổi trạng thái active của tài khoản. |

Mock Payment phục vụ `Development` và `Testing`, gồm Local Published Demo khi chạy Demo Mode. Wishlist, Reviews, Real Payment và kho phát hành game Production nằm ngoài MVP hiện tại.

## Technical stack và cấu trúc

| Thành phần | Công nghệ |
|---|---|
| Backend | ASP.NET Core Web API `net10.0`, EF Core SQL Server `10.0.15`, ASP.NET Core Identity GUID, JWT Bearer, Rate Limiting và Health Checks |
| Database local | SQL Server 2022 Express theo môi trường đã audit ở Phase 11.4 |
| Frontend | Angular Core `21.2.25`, Angular CLI `21.2.29`, TypeScript `5.9.3` Strict, RxJS `7.8.2`, Standalone Components và SCSS |
| Test và CI | xUnit `2.9.3`, WebApplicationFactory `10.0.15`, SQLite và SQL Server Live Fixtures, Vitest `4.1.12`, GitHub Actions |

`backend/` chứa Domain, Application, Infrastructure, WebApi và tests. `frontend/` chứa Angular SPA. `docs/` chứa tài liệu kiến trúc và runbooks. `deploy/` chứa scripts local, database và CI. `.github/workflows/` chứa cấu hình GitHub Actions. [Project references](docs/architecture.md) · [Frontend lockfile](frontend/package-lock.json).

## Chạy dự án trên Windows bằng Git Bash

Chạy từ thư mục gốc với .NET SDK 10, Node.js 22.12+ trên nhánh Node 22, npm 11.21.1 và SQL Server. Backend sử dụng database Development đã được cấu hình và có schema tương ứng. Cấp `ConnectionStrings:DefaultConnection` và `Jwt:SigningKey` qua User Secrets của WebApi hoặc biến môi trường `ConnectionStrings__DefaultConnection` và `Jwt__SigningKey`. Bootstrap Admin Development là cấu hình tùy chọn dành cho người vận hành. [Cấu hình môi trường và cách khởi động](docs/deployment.md).

```bash
dotnet restore backend/GameDistributionPlatform.sln
dotnet run --project backend/src/GameDistributionPlatform.WebApi/GameDistributionPlatform.WebApi.csproj --launch-profile https
```

Profile `https` lắng nghe ở `https://localhost:7255` và `http://localhost:5105`. Nếu Windows chưa tin cậy chứng chỉ phát triển của .NET, chạy `dotnet dev-certs https --trust`.

Mở terminal thứ hai tại thư mục gốc.

```bash
cd frontend
npm ci
npm start
```

Mở `http://localhost:4200`. Cấu hình `frontend/proxy.conf.json` chuyển tiếp `/api/**` tới `https://localhost:7255`. Khi triển khai, host phải phục vụ Angular và chuyển tiếp `/api/v1/**` trên cùng origin. Các route Angular như `/library` cần được trả về `index.html` khi refresh.

Khi browser khôi phục một trang đã đăng nhập từ lịch sử, Angular tải lại trang để xác minh phiên hiện tại trước khi hiển thị dữ liệu riêng tư.

## Kiểm tra runtime và phiên bản đang chạy

```bash
netstat.exe -ano -p TCP | grep -E ':(4200|5105|7255)[[:space:]]'
curl --fail --silent --show-error https://localhost:7255/openapi/v1.json -o /dev/null
curl --fail --silent --show-error 'http://localhost:4200/api/v1/games?pageSize=1'
git status --short --untracked-files=all
```

- Tìm dòng `LISTENING` và PID để xác định tiến trình giữ cổng. Nếu cần khởi động lại, dừng đúng terminal hoặc phiên Debug của dự án. Sau đó chạy lại Backend và Angular.
- Mở `https://localhost:7255/swagger` để xem Swagger UI và kiểm tra đường dẫn trong `/openapi/v1.json`. Swagger và OpenAPI được bật ở `Development`.
- Khi Admin API trả `404` nhưng Swagger của phiên bản hiện tại có route đó, kiểm tra PID, đường dẫn DLL mà phiên chạy đang dùng và proxy target. `401` trên endpoint được bảo vệ khi chưa gửi JWT xác nhận request đã tới một endpoint cần xác thực.
- Nếu DLL Debug đang bị khóa nhưng cần giữ tiến trình hiện tại chạy, build và test vào output riêng với `--artifacts-path frontend/.angular/local-dotnet` trên cả hai lệnh bên dưới. Phiên server đang chạy cần được khởi động lại riêng để tải DLL mới.

## Build và regression tests

```bash
dotnet build backend/GameDistributionPlatform.sln
dotnet test backend/GameDistributionPlatform.sln --filter 'Database!=SqlServer'
cd frontend
npm run build
TZ=Asia/Ho_Chi_Minh npm test -- --watch=false
./node_modules/.bin/tsc --noEmit -p tsconfig.app.json
./node_modules/.bin/tsc --noEmit -p tsconfig.spec.json
```

WebApi Integration Tests dùng SQLite in-memory. SQL Server concurrency cần một test database riêng đã được phép sử dụng. Sau khi triển khai, kiểm tra TLS, proxy routing và cấu hình bảo vệ endpoint xác thực trên host thực tế.

## Local Release, Demo và tài liệu

| Nội dung | Tài liệu |
|---|---|
| Bắt đầu sử dụng theo vai trò | [User Guide](docs/user-guide.md) |
| Kiến trúc, layers và runtime | [Software Architecture](docs/architecture.md) |
| Domain Model, ERD và migrations | [Database](docs/database.md) |
| HTTP routes và DTOs | [API Reference](docs/api.md) |
| Authentication, Authorization và controls | [Security](docs/security.md) |
| Order, transaction, Free Claim và Mock Payment | [Checkout & Payment](docs/checkout-payment.md) |
| Ownership và ZIP private | [My Library & Secure Download](docs/library-download.md) |
| Build, run, Verify Mode và Demo Mode | [Deployment Guide](docs/deployment.md) · [Local Release Runbook](docs/phase-11.3.md) |
| Demo Database, Backup và Restore | [Database Demo Guide](docs/phase-11.4.md) |
| CI, Health Checks và release approval | [CI Guide](docs/phase-11.5.md) |
| Fixtures, regression và baseline | [Testing Guide](docs/testing.md) |
| Hồ sơ đối chiếu tài liệu và phạm vi MVP | [Phase 11.6](docs/phase-11.6.md) |

Published Local Demo đã được xác minh qua HTTPS loopback. Remote GitHub Actions Execution và Public Deployment vẫn **NOT EXECUTED**.
