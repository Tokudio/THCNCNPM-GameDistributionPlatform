# Phase 12.3.1 · Angular Wishlist

## Git baseline và phạm vi

Branch `main` bắt đầu tại `caf4272a56e3b6dce9a1e4db6b5cdbfe3fbe2d3e` với staging trống, thay đổi Backend Phase 12.2.1, runner Phase 12.2.2B1 và bốn file `.vs` dirty có sẵn. Phase này triển khai Angular Wishlist và thêm route `wishlist` vào allowlist SPA của Local Demo cho bản publish tương lai.

## Architecture và API

`WishlistService` dùng Angular HttpClient và `API_BASE = '/api/v1'` cho list, membership, batch status, Add và Remove. Mỗi request dùng `REQUIRES_AUTH` để interceptor hiện có gắn JWT. Backend xác định owner từ JWT. Quy ước 401 và session invalidation tiếp tục do auth pipeline hiện có quản lý.

`WishlistMembership` dùng `gameId` và `addedAt`. `WishlistItem` thêm `game: WishlistGameSummary | null`. `WishlistStatusResponse` chứa `savedGameIds`. List tái sử dụng `Page<T>` với mặc định trang 1 và kích thước trang 12. `price` giữ kiểu string và dùng formatter BigInt của Store. Ngày lưu lấy từ timestamp UTC do server trả.

Batch status chỉ gửi GUID hợp lệ, loại `Guid.Empty` và giá trị trùng, chia tối đa 50 IDs mỗi request với query param `gameIds` lặp lại. Requests Wishlist độc lập với Store API, Checkout và Library API. HTTP errors được xử lý tại nơi sử dụng. Mutation có timeout và người dùng có thể retry.

## State synchronization và isolation

`WishlistStore` giữ state trong bộ nhớ theo session và GameId. UI phân biệt `unknown`, `loading`, `saved`, `not-saved` và `error`. Chỉ bắt đầu một mutation mỗi GameId và đổi membership khi server xác nhận. Nếu request lỗi, UI giữ membership đã xác minh và báo lỗi. Lượt đọc dùng dấu nhận diện riêng cho từng entry để response batch cũ mất quyền cập nhật sau một lượt đọc mới hoặc mutation thành công.

Session sử dụng một scope mới từ trạng thái Auth đã xác minh và giá trị user của `/auth/me`. Một lần đăng nhập lại cùng tài khoản tạo scope mới. Refresh hồ sơ xác thực cũng có thể làm invalidation bảo thủ. Logout, token expiry và đổi tài khoản ẩn ngay dữ liệu của scope cũ. RxJS hủy các GET theo vòng đời view và scope. Kết quả còn phản hồi trước khi việc hủy được xử lý phải qua kiểm tra scope hiện hành. My Wishlist áp dụng thêm kiểm tra request hiện hành trước khi nhận page hoặc cập nhật shared membership.

## UI và accessibility

- **Wishlist Button** dùng native button, trạng thái disabled/busy, accessible name và `aria-pressed` khi membership của toggle đã biết. Có focus indicator, thông báo lỗi qua live alert và retry. Game Card đặt button cạnh link xem chi tiết.
- **Store Home và Catalog** lấy IDs từ các cards đang hiển thị và chia sẻ state với Detail. Guest không gọi protected status. Bộ lọc, tìm kiếm và phân trang của Catalog giữ nguyên. Khi kết quả catalog đổi, lượt status cũ bị hủy hoặc bị bỏ qua.
- **Game Detail** dùng GameId từ game đã tải cho route có sẵn. Ưu tiên verified membership đã có, hoặc đọc membership độc lập khi cần. Buy, Claim, Ownership và Download tiếp tục luồng hiện hành.
- **My Wishlist** có loading, empty, error/retry và pagination. Published items hiển thị cover, title, giá và discount hiện tại, AddedAt và link bằng GameId. Unavailable items chỉ có placeholder và Remove. Sau khi xóa mục cuối của một trang vượt giới hạn, request chuyển về trang hợp lệ gần nhất. Trang được chọn thuộc scope hiện tại.
- **Routing và auth** dùng lazy-loaded `/wishlist` với `authGuard`, `data.store` và `data.protected`. Account menu có link My Wishlist. Guest nhấn một nút Wishlist đi qua login với return URL nội bộ, gồm query parameters hiện tại. `postLoginUrl()` allowlist `/wishlist` và từ chối encoding lỗi. Người dùng cần nhấn lưu sau khi đăng nhập.

## Đã kiểm tra

| Kiểm tra | Kết quả |
| --- | --- |
| TypeScript app và specs | PASS |
| Angular Production Build | PASS |
| Full Angular Vitest | 155/155 PASS, 11 files, tăng 31 case từ baseline 124 |
| Browser bundle | API base tương đối `/api/v1`, không có source maps hoặc chỉ dấu secrets đã quét |
| .NET Release Build | PASS với cảnh báo `NU1900` do môi trường không truy cập NuGet advisory feed |
| Infrastructure | 136/136 PASS |
| WebApi Integration | 222/222 PASS, gồm 23 LocalDemoHosting cases |
| SQL Server Live / E2E với API thật | NOT EXECUTED |

Vitest dùng Angular HTTP testing mocks và router fixtures. Các race tests giao response cũ sau khi xác thực session mới, kiểm tra đổi tài khoản, đăng nhập lại cùng tài khoản, token expiry và batch đến sau Add. Backend regression lọc `Database!=SqlServer` và dùng fixtures cô lập. Local Demo hosting test xác minh `GET /wishlist` trả SPA index trong TestServer.

## Database safety và Phase 12.4

Phase này không kết nối SQL Server, apply migration hay chạy suite Live. Migration `20261208081356_AddUserWishlists` và runner/SQL guard vẫn theo baseline trước Phase 12.3.1. Đã đối chiếu 127 checksum của artifact Demo Phase 11 `20261205T021516Z-d4cdcb37` và đích của `latest.txt`.

Wishlist đã được kiểm tra với mocks và backend regression. Việc xác minh end-to-end với SQL Server Testing còn phụ thuộc vào migration được phê duyệt và áp dụng. Các blocker vận hành gồm Testing `AUTO_CLOSE = ON` trong khi SQL guard yêu cầu `OFF`, exclusive window chưa được xác minh, backup readiness và restore rehearsal đang pending. Phase 12.4 có thể review source và kết quả automated tests. Đường kiểm thử live cần giải quyết migration blockers ở bước được duyệt riêng.
