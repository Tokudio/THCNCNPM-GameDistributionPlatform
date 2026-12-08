# Authentication, Authorization và Security Controls

## Authentication

Register kiểm tra email, tạo tài khoản qua `UserManager.CreateAsync` và gán role `User` trong cùng transaction. Identity kiểm tra password policy, chuẩn hóa tên/email và lưu password hash. Tài khoản mới active, với `EmailConfirmed=false`. Login kiểm tra email, hash mật khẩu và `IsActive` trước khi tạo JWT.

`JwtService` ký HS256 bằng key Base64 giải mã thành ít nhất 32 bytes. Token có issuer, audience, thời hạn, `sub` chứa GUID user, email, name, `jti` và role claims lúc phát hành. `Jwt:ExpiryMinutes` mặc định 60. WebApi xác minh issuer, audience, signature và lifetime với clock skew bằng 0. Khi token hợp lệ, middleware đọc user và roles hiện tại từ Identity, từ chối user vắng mặt/inactive và thay role claims bằng các role vừa đọc.

Angular giữ session trong memory và `sessionStorage`. Sau Login hoặc tải lại trang, `AuthService` gọi `/api/v1/auth/me` để xác minh trước khi dùng session cho màn hình được bảo vệ. Angular xóa session trên logout, khi hết hạn hoặc khi request dùng chính token hiện tại nhận `401`. Nếu `401` thuộc token cũ, session mới được giữ. Logout dọn phiên phía browser. MVP dùng access token có thời hạn, chưa có refresh token hay server-side token revocation riêng.

```mermaid
sequenceDiagram
    actor user as Người dùng
    participant spa as Angular
    participant api as WebApi
    participant identity as ASP.NET Core Identity
    participant db as SQL Server
    participant jwt as JwtService
    user->>spa: Nhập email và mật khẩu
    spa->>api: POST /api/v1/auth/login
    api->>identity: Kiểm tra mật khẩu và roles
    identity->>db: Đọc user active, hash và roles
    db-->>identity: Dữ liệu Identity
    identity-->>api: Kết quả kiểm tra
    alt Tài khoản hợp lệ
        api->>jwt: Tạo access token HS256
        jwt-->>api: Token và thời hạn
        api-->>spa: 200 AuthResponse
        spa->>api: GET /api/v1/auth/me với Bearer
        api->>api: Xác minh JWT và sub
        api->>identity: Đọc lại user active và roles
        identity->>db: Truy vấn Identity
        db-->>identity: Trạng thái và roles hiện tại
        identity-->>api: User và roles
        api-->>spa: 200 UserInfoResponse khi phiên hợp lệ
        spa-->>user: Cho phép điều hướng theo phiên và role
    else Thông tin hoặc tài khoản không hợp lệ
        api-->>spa: 401 ProblemDetails
    end
```

[AuthService backend](../backend/src/GameDistributionPlatform.Infrastructure/Services/AuthService.cs) · [JwtService](../backend/src/GameDistributionPlatform.Infrastructure/Services/JwtService.cs) · [JwtOptions](../backend/src/GameDistributionPlatform.Infrastructure/Options/JwtOptions.cs) · [JWT middleware](../backend/src/GameDistributionPlatform.WebApi/Program.cs) · [AuthService Angular](../frontend/src/app/core/auth/auth.service.ts).

## Authorization và Ownership

| Tình huống | Hành vi |
|---|---|
| Guest hoặc token đã hết hạn vào route bảo vệ | API trả `401`. Angular AuthGuard chuyển tới Sign in với `returnUrl` nội bộ. |
| Tài khoản đã xác thực thiếu role Admin | Admin endpoint trả `403`. Angular RoleGuard lấy role mới từ backend và chuyển tới Access Denied khi không đủ quyền. |
| User truy cập Order của người khác hoặc game ngoài Library | API truy vấn theo UserId từ claim `sub` rồi lọc theo ID tài nguyên. Kết quả ngoài Ownership trả `404`. |
| Admin cập nhật active status | Backend lấy actor từ JWT, kiểm tra lại actor sau khi lấy khóa và bảo vệ trường hợp tự khóa hoặc Admin active cuối cùng. User bị khóa sẽ bị từ chối ở lần xác thực tiếp theo. |

Interceptor chỉ đính Bearer cho đường dẫn tương đối dưới `/api/v1` được đánh dấu `REQUIRES_AUTH` và bỏ qua Login/Register. Angular chỉ chấp nhận `returnUrl` thuộc nhóm routes nội bộ đã xác định. Backend thực thi authorization độc lập với UI guards. [Auth interceptor](../frontend/src/app/core/auth/auth.interceptor.ts) · [Auth guards](../frontend/src/app/core/auth/auth.guards.ts) · [AdminUserService](../backend/src/GameDistributionPlatform.Infrastructure/Services/AdminUserService.cs).

## Controls tại HTTP boundary

| Control | Thực thi |
|---|---|
| Rate Limiting | Fixed window theo IP nhìn từ server với số bucket hữu hạn. Default Login 5 request/60 giây, Register 3 request/300 giây, hàng đợi bằng 0. Vượt quota trả `429 ProblemDetails`, có `Retry-After` khi lease cung cấp thời gian chờ. |
| ProblemDetails và Logging | Validation, JWT challenge, forbidden và exception handler có response định hình. Server error trả thông báo chung. `ApiRequestFailed` ghi status, loại lỗi và traceId. Login failure dùng log chung. |
| HTTPS, HSTS và Host | Local Published Demo bind HTTPS loopback với host `localhost`. Ngoài Development/Testing, WebApi yêu cầu `AllowedHosts` cụ thể và từ chối request HTTP đi tới pipeline nếu HTTPS redirect chưa có đích. `HttpSecurity:HstsEnabled` bật HSTS theo môi trường, mặc định false. |
| Trusted Reverse Proxy | Khi bật, `KnownProxies` hoặc `KnownNetworks` phải rõ ràng, `ForwardLimit` được giới hạn. Xác nhận `X-Forwarded-For` và `X-Forwarded-Proto` từ peer tin cậy. |
| API response headers | `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` và `Referrer-Policy: no-referrer` áp dụng dưới `/api`. Health responses cũng `no-store` và chỉ trả trạng thái. |
| Secure Download | API xác minh Ownership trước khi mở local ZIP, trả Attachment và giữ ZIP ngoài `wwwroot`. |

Chỉ đưa tên biến cấu hình vào tài liệu. Giá trị JWT signing key, database credential và secrets cấp ngoài repository. Bảo vệ logs khỏi password, raw JWT, Authorization header và dữ liệu cá nhân không cần thiết. [AuthRateLimiting](../backend/src/GameDistributionPlatform.WebApi/Security/AuthRateLimiting.cs) · [DeploymentSecurity](../backend/src/GameDistributionPlatform.WebApi/Security/DeploymentSecurity.cs) · [GlobalExceptionHandler](../backend/src/GameDistributionPlatform.WebApi/Exceptions/GlobalExceptionHandler.cs) · [Library & Download](library-download.md).

## Production limitations

Staging/Production tắt Mock Payment và Demo ZIP mapping. ZIP mẫu phục vụ trình diễn, production storage/distribution chưa triển khai. Public ingress và CSP chưa được xác minh đầy đủ. Production cần cấp secrets qua cơ chế bảo mật, quản lý TLS và giới hạn probe tại ingress theo chính sách vận hành.

Startup Staging/Production từ chối cấu hình bootstrap có giá trị. CLI bootstrap đã có cho catalog Demo local. Quy trình cấp Production Admin riêng còn cần thiết kế và phê duyệt. Startup validator hiện chặn catalog Development và Testing theo tên. Kiểm tra catalog Production được cấp quyền trong release review cũng cần loại Demo và RestoreCheck, vì hai tên này chưa được validator chặn riêng. [DeploymentSecurity](../backend/src/GameDistributionPlatform.WebApi/Security/DeploymentSecurity.cs) · [Phase 11.2](phase-11.2.md) · [Phase 11.5](phase-11.5.md).
