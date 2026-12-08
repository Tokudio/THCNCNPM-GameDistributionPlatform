# Phase 11.2 — Environment Configuration & Production Security Hardening

Phase 11.2 giới hạn các thao tác khởi động và bảo vệ HTTP trước khi đóng gói Local Deployment. Cấu hình Production/Staging phải được cấp riêng cho từng môi trường.

## Environment và startup

| Environment | Startup seeding | Swagger/OpenAPI | Mock checkout / Free Claim | Demo Download | HSTS tại API |
|---|---|---|---|---|---|
| Development | Có | Có | Có | Có khi có mapping | Tắt |
| Testing | Có trên fixture biệt lập | Tắt | Có | Có khi có mapping | Tắt |
| Staging / Production | Tắt | Tắt | Tắt | Tắt | Opt-in qua cấu hình |

Development giữ `appsettings.Development.json` và User Secrets. WebApi tests thay SQL Server bằng SQLite in-memory. Suite SQL Server Live chỉ chạy opt-in trên database Testing đã được kiểm tra trước khi ghi.

Trong Staging/Production, dùng `AllowedHosts`, `ConnectionStrings__DefaultConnection` và các khóa cấu hình `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey`, `Jwt__ExpiryMinutes`. `DefaultConnection` cần chỉ rõ server và database riêng, mã hóa và xác thực chứng chỉ SQL Server. Startup từ chối tên database Development/Testing đã biết, chuỗi kết nối không hợp lệ và cấu hình bootstrap còn giá trị. Validation kiểm tra cấu hình tại startup. Nó không thay thế kiểm tra kết nối, schema và chứng chỉ trên môi trường triển khai.

Signing key cần là Base64 của tối thiểu 32 byte. Cấp key riêng từng môi trường qua secret store hoặc biến môi trường do hệ thống triển khai quản lý, và chọn issuer/audience tương ứng. JWT giữ HS256, thời hạn mặc định 60 phút, kiểm tra expiry, issuer, audience, chữ ký và tài khoản/roles hiện hành. Thay signing key đơn hiện tại làm token dùng key cũ mất hiệu lực.

## Database seeding và Bootstrap Admin

API giữ cơ chế seed Roles, Categories và bootstrap tùy cấu hình trong Development/Testing. Production/Staging không gọi seeder khi start hoặc restart. Các khóa `BootstrapAdmin__Email`, `BootstrapAdmin__Password`, `BootstrapAdmin__DisplayName` chỉ dành cho Development/Testing.

Chưa triển khai công cụ Bootstrap Admin độc lập. Việc chuẩn bị schema, roles, dữ liệu ban đầu và cấp Admin trên Production thuộc một thao tác vận hành riêng, có phê duyệt và xác minh database đích. Không cấp quyền migration hoặc bootstrap cho tiến trình API thường trực.

## Reverse proxy, HTTPS, HSTS và AllowedHosts

Forwarding mặc định tắt. Chỉ bật nếu Kestrel chạy sau proxy được quản lý. Mẫu dưới đây dùng tên làm placeholder. Thay bằng host và IP/CIDR thực tế trước khi khởi động.

~~~text
AllowedHosts=<hostname-duoc-phep>[;<hostname-khac>]
ReverseProxy__Enabled=true
ReverseProxy__ForwardLimit=1
ReverseProxy__KnownProxies__0=<ip-cua-proxy>
ReverseProxy__KnownNetworks__0=<network-address>/<prefix>
HttpSecurity__HstsEnabled=false
~~~

- Chỉ cần một trong hai danh sách IP/CIDR. Mỗi CIDR dùng network address có host bits bằng 0 và prefix khác `/0`. `ForwardLimit` từ 1 đến 10, mặc định một hop. Cấu hình mạng hẹp nhất chứa đúng các proxy được quản lý.
- Kestrel xử lý `X-Forwarded-For` và `X-Forwarded-Proto` theo cặp trước redirect, HSTS, và rate limiting. Proxy cần lọc headers từ client rồi gửi lại cặp giá trị đáng tin cậy. `X-Forwarded-Host` không được dùng. Giữ `Host` hợp lệ từ ingress, hạn chế truy cập trực tiếp Kestrel và để `ASPNETCORE_FORWARDEDHEADERS_ENABLED` tắt.
- `AllowedHosts` là danh sách hostname/IP cụ thể, phân cách bằng dấu chấm phẩy, không có scheme, port hoặc wildcard. Nó kiểm tra HTTP Host. Cấu hình listener Kestrel vẫn được đặt riêng.
- Development giữ HTTPS redirect như trước. Staging/Production chỉ xử lý request có scheme HTTPS đã xác minh. Nếu middleware có đích HTTPS, HTTP được redirect. Nếu chưa xác định được đích, API trả `400` trước khi chạy controller. Ingress nên kết thúc TLS và điều hướng HTTP ở public edge.
- Nếu ingress cấp HSTS, giữ `HttpSecurity__HstsEnabled=false`. Nếu API quản lý HSTS, chỉ bật sau khi HTTPS hợp lệ. Khi bật, API gửi max-age 30 ngày cho host HTTPS phù hợp, không thêm preload hoặc includeSubDomains. localhost và các loopback hosts mặc định được loại trừ.
- Frontend và API dùng same-origin. Step này giữ nguyên CORS. Chỉ xem xét allowlist CORS khi topology thực sự yêu cầu cross-origin.

## Rate limiting, logging và response

Login dùng 5 requests/60 giây, Register dùng 3 requests/300 giây. Hai policy dùng `RemoteIpAddress` sau khi xử lý trusted proxy, tối đa 16.384 buckets IP mỗi policy và một bucket cho IP không xác định. Quota hết trả `429 ProblemDetails`, `Retry-After` và `no-store`. Quota vẫn theo instance.

`GlobalExceptionHandler` ghi một sự kiện `ApiRequestFailed` cho lỗi 5xx đã xử lý, với status, loại lỗi, loại nguyên nhân và `traceId` trùng response. Lỗi hạ tầng khi tra user qua JWT giữ HTTP 500, dùng thông báo chung. Log của request này không chứa exception message, stack trace, JWT hay SQL credentials. Staging/Production giảm log trùng và rủi ro lộ dữ liệu bằng cách tắt các category EF Core/JWT Bearer chi tiết. Khi cấu hình sink sau này cần giữ redaction và kiểm tra alert theo traceId/metrics.

Mọi response dưới `/api` dùng `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` và `Referrer-Policy: no-referrer`. Header áp dụng cả cho response lỗi do pipeline xử lý. Download vẫn là stream ZIP có attachment filename. Chưa bật CSP cho Angular. CSP và cache của SPA/static assets cần kiểm thử trên host Angular ở Step 11.3.

## Mock Payment và Secure Download

Gate phía API chặn tạo order, mock payment và Free Claim tại Staging/Production. Cấu hình client hoặc gửi request trực tiếp không thay được environment của host. Các business rules về price snapshot, transaction, idempotency và Ownership giữ nguyên.

Download vẫn kiểm tra JWT, trạng thái tài khoản và Ownership trước khi mở ZIP. Demo ZIP nằm ngoài web root, được validate basename, reparse point, định dạng ZIP và giới hạn 8 MiB. Staging/Production bỏ qua demo mapping. Package thật và payment provider chưa nằm trong phạm vi triển khai này.

## Local Demo và Production

Demo Windows vẫn có thể dùng môi trường Development bind loopback và cấu hình local riêng. Dùng certificate local đã tin cậy và đúng database demo. Không public host đang chạy Development và không dùng database fixture Live cho demo. Việc publish bundle, SPA fallback và đóng gói ZIP thuộc Step 11.3.

Trước khi public cần kiểm tra ingress/TLS, giới hạn mạng, SQL Server đã vá và có backup/restore, migration approval, health checks, secret rotation và monitoring. Gate Production cho thanh toán thật và phân phối file thật vẫn cần thiết kế riêng. TestServer kiểm tra middleware và header qua các kết nối fixture. Public ingress, certificate, CSP trên SPA và tải Production chưa được xác minh.

## Kiểm thử

Kết quả ngày 04/12/2026.

| Kiểm tra | Kết quả |
|---|---|
| .NET Release Build | Pass, 0 warnings, 0 errors |
| Infrastructure | 109 passed |
| WebApi regression | 170 passed, gồm 57 ca mới |
| Angular production build và TypeScript app/spec | Pass |
| Angular Vitest | 124 passed |
| SQL Server Live trên `GameDistributionPlatform_Test` | 15 passed |
| Tổng | 418 passed |

Các test mới bao phủ startup/restart, cấu hình JWT/SQL/Host, trusted proxy, quota theo peer, HTTPS/HSTS, logging và API cache. SQL Server Live chạy với fixture opt-in. Sau cleanup, schema fingerprint và hai migration records khớp trước khi chạy, 15 bảng dữ liệu vẫn trống. Development database nằm ngoài kết nối của test suites.
