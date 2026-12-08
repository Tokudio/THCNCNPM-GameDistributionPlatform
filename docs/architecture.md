# Kiến trúc phần mềm

GameDistributionPlatform là ứng dụng web phân phối game ở phạm vi MVP. Angular chạy trong browser, ASP.NET Core Web API phục vụ API và SQL Server lưu catalog, tài khoản, đơn hàng và quyền sở hữu. Bản Local Published Demo gộp static assets của Angular và Web API dưới một HTTPS origin.

## Clean Architecture và Dependency Injection

Mũi tên trong sơ đồ này đi từ project sử dụng sang project được tham chiếu. Angular là client gọi HTTP nên nằm ngoài đồ thị project references của .NET.

```mermaid
flowchart LR
    webApi["WebApi"] --> application["Application"]
    webApi --> infrastructure["Infrastructure"]
    infrastructure --> application
    infrastructure --> domain["Domain"]
    application --> domain
```

| Layer | Trách nhiệm trong repository |
|---|---|
| **Domain** | Chứa Entities như `Game`, `Order`, `Payment`, `UserLibrary`, enum trạng thái và `BaseEntity` cho ID/timestamps. Entities biểu diễn trạng thái mặc định và quan hệ. Kiểm tra workflow và ràng buộc lưu trữ nằm ở services và EF Core configurations. |
| **Application** | Khai báo interfaces như `IOrderService`, `IGameService`, `IGameDownloadService`, `IGamePackageStorage`. DTOs định hình dữ liệu qua HTTP. Validation có DataAnnotations và kiểm tra bổ sung như `CatalogInput`. `OrderPricing` chứa công thức giá dùng chung. |
| **Infrastructure** | Cài đặt interfaces bằng EF Core/SQL Server, ASP.NET Core Identity và JWT generation. `OrderService` xử lý Mock Payment, transaction và cấp Ownership. `LocalGamePackageStorage` mở ZIP local đã được ánh xạ. `AppDbContext` kết hợp model nghiệp vụ và Identity GUID. |
| **WebApi** | Composition root trong `Program.cs` đăng ký `DbContext`, Identity, services và middleware. Controllers xử lý binding và HTTP status. Pipeline thực thi HTTPS, Authentication, Authorization, Rate Limiting, ProblemDetails và Health Checks. Cấu hình môi trường điều khiển các chức năng Demo. |

Controller nhận interface qua DI. Ví dụ `OrdersController` gọi `IOrderService`, DI cung cấp `OrderService` cùng `AppDbContext` trong scope của request. WebApi tham chiếu Infrastructure để cấu hình composition root và các thành phần hosting cần thiết. Domain không có project reference.

[Domain project](../backend/src/GameDistributionPlatform.Domain/GameDistributionPlatform.Domain.csproj) · [Application project](../backend/src/GameDistributionPlatform.Application/GameDistributionPlatform.Application.csproj) · [Infrastructure project](../backend/src/GameDistributionPlatform.Infrastructure/GameDistributionPlatform.Infrastructure.csproj) · [WebApi project](../backend/src/GameDistributionPlatform.WebApi/GameDistributionPlatform.WebApi.csproj) · [Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs).

## Luồng request

```mermaid
flowchart LR
    browser["Người dùng trong browser"] --> angular["Angular SPA"]
    angular -->|"HTTP API tương đối"| controller["WebApi Controller"]
    controller -->|"Gọi interface"| contract["Application Contract"]
    contract -.->|"DI chọn implementation"| service["Infrastructure Service"]
    service -->|"EF Core / Identity"| sql[("SQL Server")]
    service -->|"Mở ZIP đã ánh xạ"| packages[("DemoPackages cục bộ")]
```

Mũi tên qua Application Contract thể hiện lời gọi interface lúc chạy. Quan hệ tham chiếu khi biên dịch nằm trong sơ đồ project phía trên. Đường tới `DemoPackages` áp dụng cho Secure Download trong môi trường có cấu hình mapping.

## Angular Architecture

- `app.config.ts` đăng ký router, HTTP interceptor và khởi tạo AuthService. Router dùng `loadComponent` cho các màn hình Standalone. TypeScript bật `strict`, Angular bật `strictTemplates`.
- `core/auth` quản lý session bằng Signals và `sessionStorage`. Login và phục hồi phiên xác minh lại qua `/api/v1/auth/me`. `authGuard` bảo vệ Profile, Checkout và Library. `roleGuard('Admin')` đọc role mới từ backend khi chuyển trang quản trị. Quyền thật vẫn do API kiểm tra.
- `core/services` đóng gói các request cùng origin dưới `/api/v1`. Auth interceptor chỉ đính JWT cho request tương đối hợp lệ có `REQUIRES_AUTH`. Các feature dùng RxJS để tải dữ liệu và kiểm soát trạng thái UI.
- `features/store` chứa Store, Catalog và Game Detail. `features/checkout` xử lý Review, Confirm và Result. `features/library` dùng `gameId` ở `/library/:gameId`. Nhánh `/admin` chứa Dashboard, Games, Categories, Orders và Users.

[app.config.ts](../frontend/src/app/app.config.ts) · [app.routes.ts](../frontend/src/app/app.routes.ts) · [Auth interceptor](../frontend/src/app/core/auth/auth.interceptor.ts) · [API services](../frontend/src/app/core/services) · [TypeScript config](../frontend/tsconfig.json).

| Nhóm màn hình | Angular routes |
|---|---|
| Store | `/store`, `/store/games`, `/store/games/:id` |
| Tài khoản | `/login`, `/register`, `/profile`, `/access-denied` |
| Checkout | `/checkout/:id`, `/checkout/:id/payment`, `/checkout/:id/result` |
| Library | `/library`, `/library/:gameId` |
| Admin | `/admin`, `/admin/games`, `/admin/games/new`, `/admin/games/:id/edit`, `/admin/categories`, `/admin/orders`, `/admin/orders/:id`, `/admin/users`, `/admin/users/:id` |

Route gốc chuyển tới `/store`. Wildcard chuyển tới `/login` khi Angular xử lý điều hướng. Trên published host, chỉ các SPA prefixes đã đăng ký mới có fallback khi tải URL trực tiếp.

## Runtime Deployment

```mermaid
flowchart LR
    subgraph development ["Local Development"]
        devBrowser["Browser"] --> devAngular["Angular Dev Server :4200"]
        devAngular -->|"Proxy /api"| devApi["WebApi HTTPS :7255"]
        devApi --> devDb[("SQL Server Development")]
    end
    subgraph demo ["Local Published Demo"]
        demoBrowser["Browser localhost"] --> demoApi["Kestrel HTTPS loopback, Angular static và API"]
        demoApi -->|"Demo Mode"| demoDb[("SQL Server Demo")]
        demoApi --> demoZip[("DemoPackages ngoài wwwroot")]
    end
    subgraph production ["Production tương lai, thiết kế"]
        publicBrowser["Browser"] --> ingress["Trusted TLS ingress"]
        ingress --> prodApp["Angular và WebApi cùng origin"]
        prodApp --> prodDb[("SQL Server Production riêng")]
    end
```

Development dùng Angular proxy theo repo. Published Demo dùng Kestrel HTTPS loopback. Verify Mode phục vụ static SPA nhưng trả readiness `503` và chặn controller cần database. Production trong sơ đồ là thiết kế cần duyệt. Mock Payment và Demo ZIP mapping nằm ngoài cấu hình Staging/Production.

[Angular proxy](../frontend/proxy.conf.json) · [LocalDemoHosting.cs](../backend/src/GameDistributionPlatform.WebApi/Hosting/LocalDemoHosting.cs) · [Hướng dẫn triển khai](deployment.md).

## Architecture Decisions

| Lựa chọn | Lý do và trade-off |
|---|---|
| .NET 10 và ASP.NET Core | Có DI, middleware, Identity, validation và Health Checks trong cùng hệ sinh thái. Runtime cần SDK và hosting phù hợp với `net10.0`. |
| Angular 21 | Standalone routing, Reactive Forms và TypeScript Strict giúp tổ chức luồng Store, Checkout và Admin. Build Angular là bước riêng trước khi đóng gói với WebApi. |
| SQL Server và EF Core | Relational constraints bảo vệ quan hệ và quyền sở hữu. EF Core quản lý mapping và migrations. SQLite fixture chạy nhanh, còn lock semantics được đối chiếu bằng SQL Server Live Tests. |
| Clean Architecture | Domain và application contracts ít phụ thuộc IO. DI nối với implementations ở runtime và cho phép thay provider khi test. |
| Identity và JWT | Identity quản lý hash, roles và user stores. JWT phù hợp API dùng Bearer token, còn việc đọc active status và roles ở backend mỗi request giúp cập nhật quyền kịp thời. Đổi lại request đã xác thực phụ thuộc database. |
| DTO | Giới hạn trường client được gửi, giữ response ổn định và cho phép mã hóa tiền đơn hàng theo kiểu rõ ràng. |
| Same-origin trong Local Demo | Một URL HTTPS phục vụ Static SPA, API và route refresh. Angular gọi đường dẫn tương đối theo cùng origin, còn ZIP được cấp qua API kiểm tra quyền. |
