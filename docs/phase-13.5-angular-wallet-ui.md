# Phase 13.5 · Angular Wallet UI

Triển khai Wallet UI tiếng Việt trên Angular 21 cho người dùng và Admin. Kiểm thử bằng Angular HTTP mocks và Chrome với API mock trên loopback. Wallet mặc định vẫn OFF. Phase 13.6 chờ phê duyệt.

## Baseline và phạm vi

- Branch `main`, HEAD `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Staging trống. Công việc Backend Phase 13, SQL artifacts và năm tracked `.vs` dirty đã có từ preflight.
- Source review đối chiếu Angular routes, app configuration, AuthService, JWT interceptor, guards, Header, Admin Shell, WishlistStore, OrderService, checkout state, SCSS theme và money formatter hiện có. Angular dùng API base tương đối `/api/v1`, JWT Bearer opt-in qua `REQUIRES_AUTH`, `sessionStorage` của AuthService và kiểm tra lại Admin role qua `/auth/me`.
- Baseline đo lại có 181 Vitest tests trên 11 files. TypeScript app/spec và production build đều pass. SCSS `game-catalog.scss` đã có warning 86 bytes trên ngưỡng 4,00 kB, tổng 4,09 kB. Gate D 15/15, Gate E 4/4 và Backend 409/409 là bằng chứng từ các lượt trước.
- Phạm vi gồm Angular source, frontend tests và tài liệu. Backend, Database, Published Demo, persistent Wallet configuration và Wallet Checkout nằm ngoài lượt này.

## API contracts và routes

| Angular route | API calls |
| --- | --- |
| `/wallet` | `GET /wallet/my`, `GET /wallet/my/transactions`, `GET /wallet/my/topups` |
| `/wallet/topups/new` | `GET /wallet/my`, `POST /wallet/my/topups`, `GET /wallet/my/operations/create-topup` |
| `/wallet/topups/:id` | `GET /wallet/my/topups/{id}` |
| `/admin/wallet/topups` | `GET /admin/wallet/topups` |
| `/admin/wallet/topups/:id` | `GET /admin/wallet/topups/{id}`, `POST /admin/wallet/topups/{id}/review`, `GET /admin/wallet/operations/review-topup` |

Các API paths trong bảng dùng prefix `/api/v1`. Contract đọc trực tiếp từ `WalletController`, `AdminWalletController`, DTO, enum, money policy và Wallet services. Balance, tiền, sequence và cursor giữ kiểu chuỗi như Backend trả. Status enums là số trên JSON. Create trả HTTP 201 kèm `WalletTopupResponse`; receipt đầy đủ được đọc riêng qua operation endpoint. Admin review trả `WalletOperationReceipt`. Owner và reviewer chỉ có IDs trong Admin response; UI hiển thị đúng IDs mà contract cung cấp. Cursor được coi là opaque và gửi lại nguyên dạng. Phân trang bắt đầu với giới hạn 20.

## Wallet client và state

- `WalletApiService` tái sử dụng `REQUIRES_AUTH` để interceptor hiện có gắn JWT vào relative API URL. Mutation và receipt lookup truyền `Idempotency-Key` qua header. Timeout 12 giây. Không có automatic retry. Error mapper phân biệt feature OFF, not ready, authorization, not found, conflict, rate limit, network, timeout và unknown outcome. User-facing messages dùng tiếng Việt và không in raw ProblemDetails.
- `WalletStore` dùng `signal`/`computed` cho session, read state và mutation state. Các read resources theo lifecycle trang. `switchMap` hủy GET cũ khi scope, route parameter, status filter hoặc mutation revision thay đổi. Item IDs dùng để loại trùng khi tải trang tiếp theo. Confirmed mutation làm mới các read resources đang mở. Balance chỉ lấy từ Backend response.
- AuthService công bố `verifiedSessionScope` dưới dạng opaque symbol. Một session giữ nguyên scope khi `/auth/me` refresh role. Logout, expiry và đăng nhập lại đổi scope, kể cả cùng account. Wallet đọc và hiển thị kết quả chỉ khi scope và request còn khớp. Logout xóa dữ liệu hiển thị và mutation context. Khi mất quyền Admin, kết quả Admin cũ không còn hiển thị.
- Một intent đang gửi hoặc chưa xác định chặn mutation mới trong phiên. Timeout, network error và `operation_outcome_unknown` giữ nguyên key và payload trong bộ nhớ để tra receipt hoặc gửi lại đúng thao tác. GET receipt 404 chưa xác nhận thất bại. Khi reload, key/payload in-memory mất; UI hướng dẫn kiểm tra lịch sử trước khi gửi yêu cầu mới. Wallet không thêm localStorage, sessionStorage hoặc token storage.
- Dùng lại formatter BigInt hiện có và locale `vi-VN`. `125000.00` hiển thị `125.000 ₫`, `125000.50` hiển thị `125.000,50 ₫`. Title, numbers, labels và timestamps dùng tiếng Việt, timezone `Asia/Ho_Chi_Minh`. Top-up dùng text input, chữ số nguyên dương, tối đa 16 chữ số. Khoảng 10.000–5.000.000 ₫ chỉ là tham khảo. Backend vẫn quyết định giới hạn thực tế.

## Giao diện, routing và accessibility

- Ví của tôi có summary, status, thời điểm cập nhật, giao dịch kèm BalanceAfter và tham chiếu khi có, cùng Top-up history lọc theo trạng thái. Ví chưa tạo hiển thị số dư từ response và trạng thái rỗng. Frozen vẫn đọc được dữ liệu và ẩn thao tác nạp. Feature OFF hiển thị lỗi đã bản địa hóa với nút thử lại, không thay thông tin thật bằng giá trị mặc định.
- Form Top-up báo validation cạnh trường tiền, khóa double submit và giải thích Pending trước khi số dư thay đổi. Sau khi confirm có thể vào chi tiết, về lịch sử hoặc chủ động tạo intent mới.
- Admin list có filter, refresh, cursor, owner/reviewer ID và link chi tiết. Detail có review audit. Approve yêu cầu xác nhận nội tuyến. Reject yêu cầu reason đã trim, tối đa 500 ký tự và không có ký tự điều khiển. UI chặn self-review. Conflict 409 làm mới record và giữ thông báo conflict; status cuối cùng đến từ GET.
- Các routes lazy-load và dùng lại AuthGuard hoặc Admin `canActivateChild` với role refresh. Post-login return URL chỉ chấp nhận Wallet paths nội bộ đã allowlist. Thêm link “Ví của tôi” vào menu tài khoản và “Quản lý nạp tiền” vào Admin nav. Backend quyết định quyền thao tác API.
- Các UI components đều có TS, HTML, SCSS riêng. Dùng theme tokens và focus styles hiện có. Trang dùng heading, labels, native controls, status/error roles, aria-invalid, time elements và confirmation nội tuyến có chuyển focus. Card/list chuyển về một cột ở màn hình nhỏ. Không đổi Global Theme hoặc budgets.

## Files tạo và sửa

- Tạo tại `frontend/src/app/core` gồm `models/wallet.models.ts`, `services/wallet-api.service.ts`, `services/wallet-api.service.spec.ts`, `services/wallet-store.ts` và `services/wallet-store.spec.ts`.
- Tạo tại `frontend/src/app/features/wallet` gồm `_wallet.scss`, `wallet-presentation.ts`, `wallet.spec.ts` và ba file TS/HTML/SCSS cho từng thư mục `my-wallet`, `topup-form`, `topup-detail`, `wallet-feedback`.
- Tạo `features/admin/wallet/admin-wallet-topups.ts`, `.html`, `.scss` cùng tài liệu này.
- Sửa `app.routes.ts`, `core/auth/auth.service.ts`, `core/auth/auth.guards.ts`, `features/store/components/store-header/store-header.ts` và `.html`, `features/admin/admin-layout/admin-layout.ts` và `.html`. Các đường dẫn trong mục này tính từ `frontend/src/app` trừ file tài liệu.

## Verification

| Check | Baseline | Sau Phase 13.5 |
| --- | --- | --- |
| TypeScript app/spec | PASS / PASS | PASS / PASS |
| Production build | PASS, initial `320,13 kB` | PASS, initial `321,68 kB` |
| Vitest | 181/181, 11 files | **219/219**, 14 files, **38 tests mới** |
| Component style budgets | Existing game catalog warning | Cùng warning 86 bytes, không có warning Wallet mới |
| Browser Mock E2E | Không áp dụng | **PASS** cho User, Admin và security flows trên bundle production với Chrome headless và HTTP mock loopback |

Các tests mới bao phủ URLs, auth context, precision, headers, timeout, sessions đổi account hoặc đăng nhập lại, stale read cancellation, pagination, double-submit, receipt recovery, statuses và 409 review conflict. Lượt component test đầu phát hiện thiếu `FormGroup` liên kết ở hai form. Đã sửa binding trước lần production build và regression cuối.

Chrome xác nhận guest redirect, login, Header navigation, balance theo precision, Pending top-up, history, logout và User bị chặn khỏi Admin. Luồng Admin kiểm tra focus khi mở xác nhận, approve và reject. Luồng security thử Feature OFF, timeout 12 giây rồi tra receipt cùng key, và GET chậm của User A khi chuyển sang User B. Tại viewport rộng 390 px, Wallet và Admin detail không có overflow ngang. Lượt cuối chỉ có hai create writes và hai review writes trong bộ nhớ của mock. Không có API request ngoài dự kiến. Browser profile, mock runner và screenshots dùng thư mục tạm ngoài repo.

Production bundle giữ API base tương đối `/api/v1` và không có source map files.

## Bảo toàn và Phase 13.6

- Không sửa Backend, migrations, ModelSnapshot hoặc sáu SQL artifacts Phase 13.4.1. Không mở kết nối SQL Server, gọi API live, tạo fixture database hoặc bật Wallet. `Wallet:Enabled=false` được xác nhận trực tiếp từ cấu hình.
- Published Demo `20261205T021516Z-d4cdcb37` khớp **127/127 SHA-256 files**. Staging trống, `git diff --check` PASS. Không stage, commit hoặc push.
- Không có Wallet Checkout route, giả lập trừ tiền hoặc claim ownership trong Angular Wallet. Receipt key chỉ tồn tại trong phiên hiện tại của tab đang mở. Live SQL UI chưa chạy trong Phase 13.5. Phase 13.6 cần nối Order, atomic debit, Payment và UserLibrary, kiểm tra idempotency, rollback, concurrency và ownership theo phạm vi được phê duyệt riêng.
