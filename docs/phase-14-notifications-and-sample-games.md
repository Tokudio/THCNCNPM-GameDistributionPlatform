# Phase 14 – In-App Notifications và 8 game mẫu

## A. Executive Summary

Phase 14 bổ sung chuông và trang thông báo tiếng Việt cho Mock Payment thành công và Free Claim. Catalog có tám mục mẫu với ảnh bìa SVG, mô tả tiếng Việt và giá VND.

## B. Git Baseline

Nhánh `main`, HEAD `f211e1e91d4f684466d8d314b19a57ce8b96131c`. Working tree và staging trống tại preflight. Visual Studio cập nhật năm cache `.vs` trong lúc triển khai, các file này nằm ngoài Phase 14.

## C. Source Review

Đã đối chiếu Domain, cấu hình EF Core và migration history, JWT, các luồng Order, Mock Payment, Free Claim và User Library. Việc thêm game dùng lại validation, vòng đời trạng thái và liên kết Category của `GameService`. Angular dùng lại Store Header, route guard, JWT interceptor và `GameArtwork`.

## D. Notification Architecture

Domain tạo thông báo từ sự kiện cấp quyền sở hữu. Infrastructure ghi bản ghi trong cùng transaction nghiệp vụ. Web API cung cấp truy vấn theo user. Angular giữ dữ liệu thông báo trong bộ nhớ của phiên đăng nhập.

## E. Notification Entity

`dbo.Notifications` có `Id`, `UserId`, `Type`, `Title`, `Message`, `TargetUrl`, `EventKey`, `IsRead`, `CreatedAtUtc` và `ReadAtUtc`. FK tới `AspNetUsers` dùng `NO ACTION`. Check constraint giữ `IsRead` và `ReadAtUtc` nhất quán. Hai index phục vụ phân trang và unread count. Filtered unique index `(UserId, EventKey)` áp dụng cho EventKey có giá trị.

## F. EF Core Migration

`20261214013307_AddInAppNotifications` thêm bảng, ba index và mục migration history. `Down` chỉ gỡ bảng của Phase 14. SQL đã review có SHA-256 `38623C435995E61724D46707FBCCA4F0DC004986C9F0E029430AF077481D1B47`. Mọi migration khác giữ nguyên.

## G. NotificationService

Truy vấn dùng keyset cursor theo `(CreatedAtUtc, Id)` giảm dần. `limit` mặc định 20, cho phép từ 1 đến 50. Việc đánh dấu đã đọc giữ lại thời điểm xác nhận đầu tiên. Thông báo không thuộc phiên hiện tại trả `404`.

## H. Notification API

| Method và đường dẫn | Kết quả |
|---|---|
| `GET /api/v1/notifications?cursor=…&limit=…` | `200`, `{ items, nextCursor }` |
| `GET /api/v1/notifications/unread-count` | `200`, `{ count }` |
| `PATCH /api/v1/notifications/{id}/read` | `200` và thông báo đã đọc, hoặc `404` |
| `POST /api/v1/notifications/read-all` | `204` |

## I. Order và Mock Payment

Nhánh Mock Payment thành công ghi thông báo bên cạnh cập nhật Order, Payment và User Library. EventKey dùng Order ID và loại sự kiện. Pending, thất bại, replay và rollback đã được đưa vào regression tests.

## J. Free Claim

Free Claim ghi thông báo trong transaction cấp quyền sở hữu. Target URL trỏ về `/library/{gameId}`. Thông báo này không tạo Payment.

## K. Notification Bell UI

Store Header hiển thị chuông cho user đã xác thực, badge chưa đọc và panel có các thông báo gần nhất. Panel hỗ trợ Escape, đóng khi nhấp bên ngoài, xem tất cả, đánh dấu đã đọc và thử lại khi tải lỗi.

## L. Notification Page

`/notifications` là route lazy-loaded có AuthGuard. Trang hiển thị trạng thái đọc và thời gian, có nút tải thêm, đánh dấu từng mục hoặc toàn bộ, cùng giao diện loading, empty và error. Bell, list và page đều có file `.ts`, `.html` và `.scss` riêng.

## M. NotificationStore

Signals giữ trạng thái hiển thị. RxJS liên kết yêu cầu với `verifiedSessionScope`, hủy yêu cầu của phiên cũ và chặn cập nhật khi đổi user. Count được tải khi xác thực phiên, sau mutation và khi vào trang kết quả checkout. Danh sách tải khi mở chuông hoặc trang thông báo. Dữ liệu thông báo không được ghi vào browser storage.

## N. Security và Authorization

JWT Bearer bắt buộc. Backend lấy `UserId` từ claims và lọc theo user trước khi trả dữ liệu hoặc ghi trạng thái. Response dùng `no-store`. Đường dẫn do Backend tạo là `/library/{gameId}` và Angular chỉ liên kết nếu khớp đường dẫn nội bộ chứa GUID hợp lệ.

## O. Eight Sample Games

| Game | Slug | Category | VND |
|---|---|---|---:|
| Neon Drift | `neon-drift` | Racing | 59.000 |
| Shadow Grove | `shadow-grove` | Adventure, Horror | 79.000 |
| Pixel Forge | `pixel-forge` | Simulation | 0 |
| Crimson Circuit | `crimson-circuit` | Action | 49.000 |
| Echoes of Aether | `echoes-of-aether` | RPG, Adventure | 89.000 |
| Horizon Strikers | `horizon-strikers` | Sports | 69.000 |
| Midnight Signal | `midnight-signal` | Horror | 39.000 |
| Tiny Tactics | `tiny-tactics` | Strategy | 0 |

## P. Game Categories

Tám Category đang hoạt động được tái sử dụng, với mười quan hệ mới trong `GameCategories`. Lọc theo thể loại tiếp tục dùng query public tương ứng.

## Q. Game Cover Assets

Tám SVG gốc nằm dưới `frontend/public/store/sample-games`. Validation dành riêng cho Cover cho phép đường dẫn `/store/sample-games/<slug>.svg`. Ảnh bìa đi cùng frontend, không cần hotlink. Các mục mẫu chưa có package tải xuống, license key, trailer hay bộ ảnh phụ.

## R. Game Insert Strategy

Tool `deploy/database/Phase14CatalogImport` chạy theo yêu cầu từ CLI. Nó kiểm tra Main identity, backup set, migration history, Category, title và slug trước khi dùng `GameService` tạo và publish. Một transaction Serializable bao trùm cả đợt import. Nếu dữ liệu trùng hoàn toàn tool giữ các ID hiện tại, còn xung đột sẽ dừng cả đợt.

Lần chạy trên Main thêm 8 game. Lần chạy lại với cùng backup set thêm 0 và xác nhận cả 8 bản ghi khớp.

## S. Main Backup và Migration

Main là `LAPTOP-UI1V2NBG\MSSQLSERVER`, `GameDistributionPlatformDb`, ID `30`, GUID `CA3CDD46-1A97-4B70-ACBE-2B8FEDA584B3`. Full COPY_ONLY với CHECKSUM, `RESTORE HEADERONLY` và `RESTORE VERIFYONLY WITH CHECKSUM` đã đạt. Backup set GUID `80dcd1ab-9d0f-4c54-8e26-54ece840a378`, kích thước `8.966.144` bytes, SHA-256 `9CF436835593F3B537B739FEA338BEC0A2E6E386960D85AB54428C5549C1FE5B`.

File backup nằm trong thư mục backup mặc định của SQL Server với tên `GDP.Main.Phase14.20261214T060147082Z.fdf4db4ed7d94618b4cc1532b6b20b92.bak`. Microsoft lưu ý `VERIFYONLY` kiểm tra tính đầy đủ và khả năng đọc của backup set. [Tài liệu SQL Server về RESTORE VERIFYONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-verifyonly-transact-sql)

Hai lần chạy đầu dừng do lỗi của trình điều phối PowerShell. Lần đầu dừng trước DDL, lần sau rollback transaction khi script đối chiếu schema gọi nhầm alias. Mỗi lần tiếp tục đều đối chiếu lại baseline và backup. Lần cuối commit đúng migration `20261214013307_AddInAppNotifications`. SHA-256 của schema sau migration là `B73B10B398EB92D59817447CCCE666A50BC274C277ACB21C0FD6DA431EE1E0CD`.

## T. Main Data Preservation

Fingerprint theo khóa của các bản ghi cũ trong 20 bảng nghiệp vụ và Identity khớp baseline. Các thay đổi về số lượng gồm Games 3 → 11, GameCategories 6 → 16, Users 10 → 11, Orders 5 → 6, UserLibraries 5 → 6 và Notifications 0 → 1. Tài khoản smoke có một UserRole và một OrderItem. Payments vẫn có 5, GameMedia 2 và Wishlist 1. Không có EventKey trùng hoặc thông báo thiếu quyền sở hữu tương ứng.

## U. Backend Tests

.NET Release build đạt với 0 warnings và 0 errors. Offline regression đạt 470/470, gồm 162 Infrastructure và 308 Web API. Bảy test Notifications kiểm tra JWT, dữ liệu giữa các user, unread count, cursor, idempotency, Mock Payment và Free Claim, rollback cùng unique index.

## V. Frontend Tests

TypeScript app/spec và Angular production build đều đạt. Vitest đạt 238/238 trong 16 test files. Production build báo hai SCSS budget warnings cho `game-catalog.scss` và `store-header.scss`.

## W. Chrome Mock E2E

Chrome headless đạt ở chiều rộng 390 px, gồm login, badge, panel loading, tải lỗi và thử lại, đánh dấu một mục/toàn bộ, lọc liên kết ngoài và mở trang thông báo.

## X. Main Smoke Tests

Web API và Chrome xác nhận đủ 8 bản ghi Published với giá, Category và cover tương ứng. Search `Neon Drift` và bộ lọc Racing trả về đúng game. Chrome xác nhận ảnh bìa tải được ở Catalog và Game Detail.

Fixture `80d60d4c7def` claim Pixel Forge qua API, retry trả `409`, sau đó Chrome xác nhận badge `1`, đánh dấu thông báo đã đọc và mở đúng Library Detail. Unread count cuối cùng là `0`. User ID `17fb310a-7687-46dd-309c-08df59a8468e`, Order ID `bd51fd1a-0f09-4ce3-87ae-d0f169f3768c`, Notification ID `5e75ba07-a9e9-4d02-8991-8bddbb520d51`. Các bản ghi fixture được giữ lại để truy vết. Mock Payment được kiểm tra ở bộ test offline.

## Y. F5 Launch Verification

Trong VS Code, chọn **GameDistributionPlatform (Main)** dưới **Run and Debug**, rồi nhấn **F5**. Profile build Web API vào `bin/Debug/local-main` và mở `http://localhost:4200/store`. Angular dùng cùng cấu hình Development với `npm start`, proxy `/api/**` về `http://localhost:5105`. HTTPS của Web API dùng `https://localhost:7255`. Đăng nhập để thấy chuông hoặc mở `/notifications` để xem danh sách.

Trong smoke Phase 14, tiến trình trên cổng `7255` giữ các DLL Debug mặc định, nên cần một thư mục build tạm. Cấu hình F5 hiện dùng thư mục Debug riêng và kiểm tra cổng trước khi khởi động. Khi chưa đăng nhập, endpoint Notifications trả `401` cả trực tiếp lẫn qua proxy.

## Z. Files Created/Modified

- Backend Domain, Application, Infrastructure và Web API thêm Notification entity, DTO, service, EF mapping, migration và controller. `OrderService` tích hợp hai sự kiện. Validation Catalog và DTO hỗ trợ cover SVG nội bộ.
- Frontend thêm API service, store và ba component Notifications. Sửa route, AuthGuard return URL, Store Header, `GameArtwork`, phần form quản trị game và các test fixtures dùng Header.
- Thêm tám SVG, tool import catalog, test Notification API, test Vitest và tài liệu này. Hai test migration cũ chọn migration theo đúng tên để giữ đầy đủ kiểm tra Wallet khi có migration mới.

## AA. Protected Database Safety

Published Demo đối chiếu đủ 127/127 file SHA-256. Đối chiếu metadata, migration history và các bảng nghiệp vụ được lấy mẫu ở Test, Demo, Demo RestoreCheck, Wallet Sandbox và Wallet Sandbox RestoreCheck đều khớp baseline. Trên Main, Wallet giữ số lượng 2 Wallets, 3 Ledger Entries, 3 Top-up Requests và 7 Wallet Operations, cùng fingerprint của từng bản ghi.

## AB. Git Safety

Phase 14 có 52 paths trong working tree, ngoài 5 cache `.vs` do IDE cập nhật. `git diff --check` và `git diff --cached --check` đạt. Staging trống. Không có commit hoặc push từ lượt này. Cache `.vs`, file backup và build artifacts nằm ngoài danh sách file Phase 14.

## AC. Known Limitations

MVP cập nhật qua thao tác ứng dụng. Phạm vi gồm hai sự kiện cấp quyền sở hữu mới và không backfill giao dịch cũ. Wallet, Welcome Notification, Email, SignalR, Push và Message Queue nằm ngoài phạm vi. Môi trường khác cần áp dụng migration trước khi chạy bản Web API mới.

## AD. Final Recommendation

Sẵn sàng cho Final Review. Main migration, import và smoke đã đạt. Chủ dự án có thể xác nhận lần mở từ IDE trước khi duyệt commit.

## Giải thích cho sinh viên

1. `Notification` là bản ghi sự kiện mà một người dùng có thể xem và đánh dấu đã đọc.
2. Foreign Key tới `AspNetUsers` đảm bảo bản ghi luôn trỏ đến một tài khoản hợp lệ. `NO ACTION` yêu cầu xử lý thông báo trước khi xóa tài khoản.
3. Claims của JWT cho Backend biết user đang thao tác. Lọc bằng claims giữ dữ liệu từng tài khoản tách biệt dù client sửa URL.
4. `EventKey` biểu diễn một sự kiện nghiệp vụ cố định. Unique index bảo vệ trước việc replay hoặc ghi đồng thời.
5. Angular `NotificationStore` dùng Signals cho giao diện và RxJS cho HTTP. Khi đổi phiên, store ẩn dữ liệu cũ và loại phản hồi đến muộn.
6. Unread count đếm hàng có đúng `UserId` và `IsRead = false`. Index hỗ trợ điều kiện lọc này.
7. Backend lưu trạng thái đọc để kết quả tồn tại sau refresh và nhất quán giữa các trình duyệt khi tải lại.
8. `GameCategories` nối game với Category theo quan hệ nhiều-nhiều, nên cùng game có thể xuất hiện ở nhiều bộ lọc.
9. Import idempotent giúp chạy lại sau gián đoạn mà vẫn giữ nguyên giá, quan hệ và ID đã cấp.
10. Backup tạo điểm khôi phục trước khi đổi schema hoặc thêm dữ liệu Main. Kiểm tra checksum và backup identity giảm nguy cơ dựa vào file nhầm hoặc hỏng.
