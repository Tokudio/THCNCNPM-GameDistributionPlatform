# Câu hỏi và trả lời khi bảo vệ GameDistributionPlatform

## A. Tổng quan đồ án

**1. Đề tài giải quyết bài toán gì?**

Đề tài nối việc tìm game, Checkout, xác nhận quyền sở hữu và tải tệp vào một ứng dụng. Ví dụ sau khi Order Signal Path được thanh toán mô phỏng, game xuất hiện trong Library của Buyer. [Kịch bản Checkout](checkout-payment.md).

**2. Vì sao xây dựng nền tảng phân phối game?**

Bài toán kết hợp catalog có giá và trạng thái phát hành, transaction thanh toán và dữ liệu riêng của người chơi. Nhờ đó có thể kiểm chứng từ UI đến API và SQL Server trong cùng một luồng. [Kiến trúc](architecture.md).

**3. Hệ thống phục vụ ai?**

Guest xem Store, User đăng nhập để Checkout và dùng Library, Admin quản lý catalog và tài khoản, xem Orders và Dashboard. [User Guide](user-guide.md).

**4. MVP gồm những gì?**

Catalog, tìm kiếm và lọc, đăng ký và đăng nhập, Checkout mô phỏng, Free Claim, Library, tải ZIP mẫu và quản trị. Bản Local Demo phục vụ Angular và API cùng origin. [Angular routes](../frontend/src/app/app.routes.ts) · [Local Demo Hosting](../backend/src/GameDistributionPlatform.WebApi/Hosting/LocalDemoHosting.cs).

**5. Hạn chế lớn nhất hiện nay là gì?**

Thanh toán mô phỏng và tệp ZIP mẫu giới hạn phạm vi thương mại. Triển khai công khai cần real payment, private storage, ingress/TLS/CSP, secrets, monitoring, backup vận hành và cấp Production Admin. [Security](security.md#production-limitations).

## B. Backend và Clean Architecture

**6. Vì sao chọn ASP.NET Core?**

ASP.NET Core cung cấp routing, DI, middleware, JWT Bearer và built-in Rate Limiting. Ví dụ `Program.cs` đăng ký Identity, policy và dịch vụ rồi pipeline áp dụng chúng đối với từng request. [Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs).

**7. Clean Architecture là gì?**

Tổ chức hệ thống để business model và contracts đứng độc lập với framework giao diện và lưu trữ. Ở đây Application định nghĩa interface, Infrastructure thực thi bằng EF Core, WebApi ghép chúng ở composition root. [Kiến trúc và project references](architecture.md#clean-architecture-và-dependency-injection).

**8. Bốn lớp đảm nhận việc gì?**

Domain chứa `Game` và `Order`. Application chứa `IOrderService`, DTO và logic tính giá. Infrastructure triển khai OrderService và lưu dữ liệu. WebApi cung cấp OrdersController và cấu hình JWT. [Domain và Application](architecture.md#clean-architecture-và-dependency-injection) · [OrdersController](../backend/src/GameDistributionPlatform.WebApi/Controllers/OrdersController.cs).

**9. Dependency Injection dùng thế nào?**

Container tạo đối tượng và truyền dependencies theo lifetime đã đăng ký. Ví dụ controller nhận `IOrderService`, còn service nhận DbContext scoped theo request. [Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs) · [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs).

**10. DTO khác Entity thế nào?**

Entity đại diện dữ liệu và quan hệ lưu trữ. DTO định hình contract HTTP. `CreateOrderRequest` chỉ nhận GameId. `OrderResponse` có các trường tổng tiền, còn client không điều khiển các trường đó lúc tạo. [Order DTOs](../backend/src/GameDistributionPlatform.Application/DTOs/OrderDtos.cs).

**11. Vì sao đưa logic ra khỏi Controller?**

Controller lấy định danh từ JWT, tiếp nhận DTO và quyết định status HTTP. Service giữ xác thực nghiệp vụ, transaction và quy tắc Ownership để kiểm thử độc lập với transport. [OrdersController](../backend/src/GameDistributionPlatform.WebApi/Controllers/OrdersController.cs) · [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs).

## C. SQL Server và EF Core

**12. EF Core làm gì?**

EF Core ánh xạ entity sang bảng, chuyển LINQ thành truy vấn và lưu thay đổi. Ví dụ `AppDbContext` dùng entity configurations để áp dụng keys, indexes và constraints cho Orders, Payments và dữ liệu catalog. [AppDbContext](../backend/src/GameDistributionPlatform.Infrastructure/Data/AppDbContext.cs).

**13. Migration là gì?**

Migration ghi lịch sử tiến hóa của schema. Migration đầu tạo schema, migration thứ hai tạo unique filtered EmailIndex. SQL Server lưu version đã áp dụng trong `__EFMigrationsHistory`. [Migrations](../backend/src/GameDistributionPlatform.Infrastructure/Data/Migrations).

**14. Primary Key và Foreign Key là gì?**

Primary Key định danh dòng trong bảng. Foreign Key đảm bảo dòng được tham chiếu tồn tại. Ví dụ `UserLibraries.OrderItemId` chỉ đến OrderItem cấp quyền cho game. [ERD nghiệp vụ](database.md#erd-nghiệp-vụ).

**15. Unique Index có tác dụng gì?**

Ràng buộc duy nhất ở DB vẫn có hiệu lực khi nhiều request chạy đồng thời. Ví dụ `(UserId, GameId)` bảo vệ một Ownership trên mỗi game và người chơi. [UserLibraryConfiguration](../backend/src/GameDistributionPlatform.Infrastructure/Data/Configurations/UserLibraryConfiguration.cs).

**16. Transaction bảo vệ Checkout ra sao?**

Payment, Order Paid và Ownership commit cùng nhau trong giao dịch thành công. Khi có lỗi trước commit, transaction chưa commit được rollback và các bản ghi không xuất hiện rời rạc. [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs).

**17. Serializable là gì?**

Isolation level này bảo vệ các lần đọc dùng để quyết định ghi trong transaction, gồm việc ngăn phantom theo phạm vi khóa của SQL Server. Checkout áp dụng nó để kiểm tra và ghi Order/Ownership nhất quán. [Phân tích isolation](checkout-payment.md#transaction-và-sql-server-concurrency).

**18. UPDLOCK và HOLDLOCK dùng để làm gì?**

OrderService dùng chúng trên dòng user active. `UPDLOCK` lấy update lock và `HOLDLOCK` giữ ngữ nghĩa Serializable cho truy vấn. Hai request ghi Checkout cùng user phải tuần tự qua bước khóa này. [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs).

**19. Deadlock có thể xảy ra không?**

Có. SQL Server có thể chọn một transaction làm victim. Checkout map lỗi `1205` và hai unique violations `2601`, `2627` thành conflict. Test lock timeout `1222` ở service chứng minh lần ghi chưa hoàn tất và có thể thử lại sau khi nhả khóa. Lỗi `1222` chưa có mapping HTTP riêng. [Phân tích concurrency](checkout-payment.md#transaction-và-sql-server-concurrency).

**20. Idempotency giải quyết điều gì?**

Retry cùng outcome của Mock Payment đã lưu trả kết quả cũ. Khóa `mock:{order.Id:N}` và unique index giới hạn Payment trùng. Ví dụ mất phản hồi sau khi commit thì đọc Order hoặc gửi lại đúng outcome. [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs) · [PaymentConfiguration](../backend/src/GameDistributionPlatform.Infrastructure/Data/Configurations/PaymentConfiguration.cs).

## D. Authentication và Security

**21. JWT là gì?**

JWT là token chứa claims, ký HS256 trong MVP. Backend kiểm chữ ký, issuer, audience và hạn dùng, rồi tìm user theo `sub`. JWT payload có thể đọc được nên tránh trình chiếu hoặc ghi token vào log. [JwtService](../backend/src/GameDistributionPlatform.Infrastructure/Services/JwtService.cs) · [Bearer setup](../backend/src/GameDistributionPlatform.WebApi/Program.cs).

**22. Authentication khác Authorization thế nào?**

Authentication xác định danh tính, ví dụ JWT hợp lệ gắn với Buyer. Authorization kiểm tra quyền, ví dụ chỉ Admin vào Dashboard API. Guest nhận 401, Buyer có phiên hợp lệ nhưng thiếu role nhận 403. [Admin Dashboard controller](../backend/src/GameDistributionPlatform.WebApi/Controllers/AdminDashboardController.cs) · [Authorization](security.md#authorization-và-ownership).

**23. Vì sao cần kiểm tra IsActive?**

Trạng thái có thể thay đổi sau khi phát token. Middleware đối chiếu lại tài khoản, từ chối user inactive và cập nhật role claims bằng dữ liệu Identity. [Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs).

**24. Vì sao Angular Guard chưa đủ?**

Angular Guard điều hướng giao diện. HTTP request có thể đến API trực tiếp, vì vậy controller vẫn cần JWT Bearer và role authorization. [Angular guards](../frontend/src/app/core/auth/auth.guards.ts) · [Security](security.md#authorization-và-ownership).

**25. Ownership được kiểm tra ở đâu?**

LibraryController lấy UserId từ JWT, UserLibraryService lọc theo UserId và GameId. Download Info và Download đều gọi kiểm tra Ownership trước khi truy cập ZIP. [LibraryController](../backend/src/GameDistributionPlatform.WebApi/Controllers/LibraryController.cs) · [GameDownloadService](../backend/src/GameDistributionPlatform.Infrastructure/Services/GameDownloadService.cs).

**26. Rate Limiting có ích gì?**

Giới hạn số request login/register trong cửa sổ thời gian theo IP quan sát được. Ví dụ login mặc định 5 request trong 60 giây, vượt quota trả 429. Reverse proxy cần cấu hình nguồn tin cậy để IP có ý nghĩa. [AuthRateLimiting](../backend/src/GameDistributionPlatform.WebApi/Security/AuthRateLimiting.cs).

**27. Vì sao dùng HTTPS?**

TLS giữ bí mật mật khẩu, Bearer token và response trên đường truyền, đồng thời xác thực endpoint qua chứng chỉ. Local Demo bind HTTPS loopback và dùng certificate localhost đã trust. [Local Demo Hosting](../backend/src/GameDistributionPlatform.WebApi/Hosting/LocalDemoHosting.cs) · [Deployment](deployment.md).

## E. Frontend

**28. Vì sao dùng Angular?**

Angular cung cấp Router, HttpClient, Forms và công cụ build. Project dùng routes lazy-loaded để tách các màn hình Store, Library, Checkout và Admin. [Angular routes](../frontend/src/app/app.routes.ts).

**29. Standalone Components là gì?**

Component khai báo dependencies tại `imports` và tải được theo route. Ví dụ Payment Result tự nhập RouterLink và dùng HTML, SCSS riêng. [Payment Result](../frontend/src/app/features/checkout/payment-result/payment-result.ts).

**30. HTTP Interceptor làm gì?**

Nó gắn Bearer vào request API tương đối được đánh dấu cần auth. Khi nhận 401 cho token đang dùng, interceptor cập nhật phiên. Request external và Login/Register đi ngoài luồng gắn Bearer. [Auth interceptor](../frontend/src/app/core/auth/auth.interceptor.ts).

**31. RxJS dùng làm gì?**

RxJS xử lý luồng bất đồng bộ, gồm lấy route parameters rồi tải dữ liệu qua HttpClient. Library Detail dùng các operators để chuyển request khi GameId thay đổi và quản lý lỗi. [Library Game Detail](../frontend/src/app/features/library/library-game-detail/library-game-detail.ts).

**32. Router và Route Guard khác nhau ở điểm nào?**

Router ánh xạ đường dẫn tới component. Guard kiểm tra điều kiện trước activation. Ví dụ `/library/:gameId` được AuthGuard bảo vệ, nhóm `/admin` có RoleGuard. [Angular routes](../frontend/src/app/app.routes.ts) · [Angular guards](../frontend/src/app/core/auth/auth.guards.ts).

## F. Deployment và Testing

**33. Release Build khác Debug thế nào?**

Release build dùng cấu hình tối ưu cho chạy và phát hành. Debug hỗ trợ vòng lặp phát triển. Script Local Demo build .NET Release và Angular Production rồi tạo thư mục mới cho artifact. [Build script](../deploy/local/build.ps1).

**34. dotnet publish dùng để làm gì?**

Tạo output chạy được kèm DLL, dependencies và runtimeconfig. Bản Local Demo là framework-dependent và cần runtime .NET/ASP.NET Core 10 phù hợp trên host. Angular browser output được chép vào `wwwroot`. [Build script](../deploy/local/build.ps1).

**35. Kestrel làm gì trong Demo?**

Kestrel nhận HTTPS trên loopback, phục vụ Angular static files và ASP.NET Core API cùng origin. SPA fallback phục vụ route Angular. Prefix API và Health có route handling riêng. [LocalDemoHosting.cs](../backend/src/GameDistributionPlatform.WebApi/Hosting/LocalDemoHosting.cs).

**36. GitHub Actions có tác dụng gì?**

Workflow định nghĩa hai job restore, build và test Backend/Frontend có thể lặp lại. Local lint đã chạy, kết quả runner GitHub chờ xác minh sau push được duyệt. [CI workflow](../.github/workflows/ci.yml) · [Phase 11.5](phase-11.5.md).

**37. Liveness khác Readiness thế nào?**

`/health/live` cho biết process xử lý được request. Readiness thử `SELECT 1` với SQL nên Demo báo 200 khi kết nối được, Verify báo 503 theo thiết kế. Readiness chỉ kiểm tra connectivity. [HealthEndpoints.cs](../backend/src/GameDistributionPlatform.WebApi/Hosting/HealthEndpoints.cs).

**38. Unit Test và Integration Test có vai trò gì?**

Unit test có thể kiểm tra tính Discount bằng dữ liệu đầu vào nhỏ. Integration test đi qua controller, model validation, middleware và persistence fixture, ví dụ Admin API trả 403 với User. [Testing Guide](testing.md).

**39. Test live SQL Server chứng minh gì?**

Suite chạy với SQL Server thật trên catalog Testing riêng để kiểm chứng transaction, isolation, duplicate races, deadlock/lock timeout và rollback. Đó là các hành vi SQLite không đại diện đầy đủ. [SQL Live fixture](../backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer/SqlServerFixture.cs) · [Concurrency tests](../backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer/SqlServerConcurrencyTests.cs).

**40. Vì sao cần cả Backup và Restore?**

Backup giữ dữ liệu tại một mốc. Restore rehearsal kiểm chứng có thể phục hồi và kiểm tra schema, integrity. Bản hiện có chụp trước Checkout, nên RestoreCheck có 0 Orders, Payments và Ownership. [Backup và Restore](phase-11.4.md#backup-và-restore).

## G. Demo và Production

**41. Vì sao dùng Mock Payment?**

Để trình bày bước xác nhận, success/failure và retry cùng outcome trong phạm vi MVP. Request truyền outcome mô phỏng, server lấy giá và currency từ Order snapshot. [OrderService](../backend/src/GameDistributionPlatform.Infrastructure/Services/OrderService.cs).

**42. Vì sao Checkout mô phỏng tắt ở Production?**

Mock Payment có thể cấp Ownership từ outcome do client yêu cầu. Checkout availability chỉ bật các write endpoints tại môi trường local phù hợp và Testing. Mở thương mại cần provider được tích hợp và quy trình xác nhận giao dịch riêng. [Program.cs](../backend/src/GameDistributionPlatform.WebApi/Program.cs) · [Checkout gate](checkout-payment.md#idempotency-và-môi-trường).

**43. ZIP được bảo vệ như thế nào?**

API kiểm JWT và Ownership, rồi ánh xạ GameId sang ZIP basename đã xác nhận. Tệp nằm trong `DemoPackages` ngoài `wwwroot`, giới hạn 8 MiB, được stream qua endpoint Download. Mapping Demo bị tắt ở Staging/Production. [LocalGamePackageStorage](../backend/src/GameDistributionPlatform.Infrastructure/Storage/LocalGamePackageStorage.cs) · [Library Download](library-download.md).

**44. Cần những gì trước khi triển khai Public Production?**

Cần môi trường riêng với ingress tin cậy, TLS, CSP, secrets, database guard, backup/restore, monitoring và cấp Admin. Để mở phân phối game thương mại còn cần provider thanh toán thật và private storage. [Release Checklist](final-checklist.md) · [Production review](phase-11.7.md).

**45. Nếu phát triển tiếp thì ưu tiên gì?**

Ưu tiên đáp ứng các release gates cho môi trường Production. Sau đó có thể tích hợp provider thanh toán, xác minh giao dịch phía server và cấp package qua private storage. [Production limitations](security.md#production-limitations).
